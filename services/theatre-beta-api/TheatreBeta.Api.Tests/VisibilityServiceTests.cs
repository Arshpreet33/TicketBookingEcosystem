using Microsoft.EntityFrameworkCore;
using TheatreBeta.Api.Data;
using TheatreBeta.Api.Features;

namespace TheatreBeta.Api.Tests;

public class VisibilityServiceTests
{
    [Theory]
    [InlineData("theatre", false)]
    [InlineData("theatre", true)]
    [InlineData("screen", false)]
    [InlineData("screen", true)]
    [InlineData("movie", false)]
    [InlineData("movie", true)]
    [InlineData("screening", false)]
    [InlineData("screening", true)]
    public async Task Hidden_resources_are_not_discoverable_or_bookable(string resource, bool deleted)
    {
        await using var db = CreateContext();
        var (theatre, screen, movie, screening, seat) = await SeedAsync(db);
        EntityMetadata entity = resource switch
        {
            "theatre" => theatre,
            "screen" => screen,
            "movie" => movie,
            "screening" => screening,
            _ => throw new ArgumentOutOfRangeException(nameof(resource))
        };
        if (deleted) entity.IsDeleted = true;
        else entity.IsActive = false;
        await db.SaveChangesAsync();

        var service = new BookingService(db);
        var theatres = await service.GetTheatresAsync(default);
        if (resource == "theatre") Assert.Empty(theatres);
        else Assert.Single(theatres);

        var screenings = await service.GetScreeningsAsync(theatre.PublicId, null, 1, 100, default);
        if (resource == "theatre") Assert.Null(screenings);
        else Assert.Empty(screenings!);
        Assert.Null(await service.GetAvailabilityAsync(theatre.PublicId, screening.PublicId, default));
        var result = await service.CreateOrderAsync(
            theatre.PublicId, screening.PublicId, [seat.PublicId], "client", default);
        Assert.Equal(CreateOrderStatus.NotFound, result.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Hidden_seats_are_not_discoverable_or_bookable(bool deleted)
    {
        await using var db = CreateContext();
        var (theatre, _, _, screening, seat) = await SeedAsync(db);
        if (deleted) seat.IsDeleted = true;
        else seat.IsActive = false;
        await db.SaveChangesAsync();

        var service = new BookingService(db);
        Assert.Empty((await service.GetAvailabilityAsync(theatre.PublicId, screening.PublicId, default))!);
        var result = await service.CreateOrderAsync(
            theatre.PublicId, screening.PublicId, [seat.PublicId], "client", default);
        Assert.Equal(CreateOrderStatus.InvalidSeats, result.Status);
    }

    [Fact]
    public async Task Hidden_order_and_ticket_seat_still_reserve_inventory_and_receipt_remains_accessible()
    {
        await using var db = CreateContext();
        var (theatre, screen, movie, screening, seat) = await SeedAsync(db);
        var order = new TicketOrder
        {
            Screening = screening,
            ClientId = "client",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            IsActive = false,
            IsDeleted = true,
            Seats = [new TicketSeat { ScreeningId = screening.Id, Seat = seat, IsActive = false, IsDeleted = true }]
        };
        db.TicketOrders.Add(order);
        await db.SaveChangesAsync();

        var service = new BookingService(db);
        var available = Assert.Single((await service.GetAvailabilityAsync(theatre.PublicId, screening.PublicId, default))!);
        Assert.False(available.IsAvailable);

        foreach (var entity in new EntityMetadata[] { theatre, screen, movie, screening, seat })
        {
            entity.IsActive = false;
            entity.IsDeleted = true;
        }
        await db.SaveChangesAsync();

        var receipt = await service.GetOrderAsync(theatre.PublicId, order.PublicId, "client", default);
        Assert.NotNull(receipt);
        Assert.Equal(new[] { seat.PublicId }, receipt.SeatIds);
        Assert.Null(await service.GetOrderAsync(theatre.PublicId, order.PublicId, "other-client", default));
    }

    [Fact]
    public async Task Status_does_not_control_discovery_or_new_orders()
    {
        await using var db = CreateContext();
        var (theatre, screen, movie, screening, seat) = await SeedAsync(db);
        foreach (var entity in new EntityMetadata[] { theatre, screen, movie, screening, seat })
            entity.Status = "Inactive";
        await db.SaveChangesAsync();

        var service = new BookingService(db);
        Assert.Single(await service.GetTheatresAsync(default));
        Assert.Single((await service.GetScreeningsAsync(theatre.PublicId, null, 1, 100, default))!);
        Assert.True(Assert.Single((await service.GetAvailabilityAsync(theatre.PublicId, screening.PublicId, default))!).IsAvailable);
        var result = await service.CreateOrderAsync(
            theatre.PublicId, screening.PublicId, [seat.PublicId], "client", default);
        Assert.Equal(CreateOrderStatus.Created, result.Status);
    }

    private static TheatreDbContext CreateContext() => new(
        new DbContextOptionsBuilder<TheatreDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<(Theatre, Screen, Movie, Screening, Seat)> SeedAsync(TheatreDbContext db)
    {
        var theatre = new Theatre { Name = "Beta", TimeZoneId = "America/Edmonton" };
        var screen = new Screen { Name = "Screen 1", Theatre = theatre };
        var movie = new Movie { Title = "Film", RuntimeMinutes = 90 };
        var screening = new Screening { Screen = screen, Movie = movie, StartsAtUtc = DateTimeOffset.UtcNow.AddDays(1) };
        var seat = new Seat { Screen = screen, Label = "A1" };
        db.AddRange(screening, seat);
        await db.SaveChangesAsync();
        return (theatre, screen, movie, screening, seat);
    }
}
