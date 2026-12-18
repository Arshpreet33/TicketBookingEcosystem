using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Tests;

public class VisibilityEndpointTests
{
    [Theory]
    [InlineData("theatre", false)]
    [InlineData("theatre", true)]
    [InlineData("screen", false)]
    [InlineData("screen", true)]
    [InlineData("movie", false)]
    [InlineData("movie", true)]
    [InlineData("showtime", false)]
    [InlineData("showtime", true)]
    public async Task Unavailable_resources_are_not_listed_or_bookable(string resource, bool deleted)
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var data = await SeedAsync(factory, data =>
        {
            EntityMetadata entity = resource switch
            {
                "theatre" => data.Theatre,
                "screen" => data.Screen,
                "movie" => data.Movie,
                "showtime" => data.Showtime,
                _ => throw new ArgumentOutOfRangeException(nameof(resource))
            };
            if (deleted) entity.IsDeleted = true;
            else entity.IsActive = false;
        });

        var theatres = await client.GetFromJsonAsync<JsonElement>("/api/theatres");
        Assert.Equal(resource == "theatre" ? 0 : 1, theatres.GetArrayLength());

        var showtimes = await client.GetAsync($"/api/theatres/{data.Theatre.PublicId}/showtimes");
        if (resource == "theatre")
            Assert.Equal(HttpStatusCode.NotFound, showtimes.StatusCode);
        else
        {
            Assert.Equal(HttpStatusCode.OK, showtimes.StatusCode);
            var items = await showtimes.Content.ReadFromJsonAsync<JsonElement[]>();
            Assert.NotNull(items);
            Assert.Empty(items);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(
            $"/api/theatres/{data.Theatre.PublicId}/showtimes/{data.Showtime.PublicId}/seats")).StatusCode);
        var booking = await client.PostAsJsonAsync($"/api/theatres/{data.Theatre.PublicId}/bookings",
            new { showtimeId = data.Showtime.PublicId, seatIds = new[] { data.Seat.PublicId } });
        Assert.Equal(HttpStatusCode.NotFound, booking.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unavailable_seat_is_hidden_and_cannot_be_booked(bool deleted)
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var data = await SeedAsync(factory, data =>
        {
            if (deleted) data.Seat.IsDeleted = true;
            else data.Seat.IsActive = false;
        });
        var seats = await client.GetFromJsonAsync<JsonElement[]>(
            $"/api/theatres/{data.Theatre.PublicId}/showtimes/{data.Showtime.PublicId}/seats");
        Assert.Empty(seats!);
        var booking = await client.PostAsJsonAsync($"/api/theatres/{data.Theatre.PublicId}/bookings",
            new { showtimeId = data.Showtime.PublicId, seatIds = new[] { data.Seat.PublicId } });
        Assert.Equal(HttpStatusCode.BadRequest, booking.StatusCode);
    }

    [Fact]
    public async Task Existing_booking_seat_reserves_inventory_even_when_its_flags_are_disabled()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var data = await SeedAsync(factory, data =>
        {
            data.Booking.IsActive = false;
            data.Booking.IsDeleted = true;
            data.BookingSeat.IsActive = false;
            data.BookingSeat.IsDeleted = true;
        }, includeBooking: true);

        var seats = await client.GetFromJsonAsync<JsonElement[]>(
            $"/api/theatres/{data.Theatre.PublicId}/showtimes/{data.Showtime.PublicId}/seats");
        var seat = Assert.Single(seats!);
        Assert.Equal(data.Seat.PublicId, seat.GetProperty("seatId").GetGuid());
        Assert.False(seat.GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task Existing_booking_receipt_remains_visible_when_related_resources_are_inactive()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var data = await SeedAsync(factory, data =>
        {
            data.Theatre.IsDeleted = true;
            data.Screen.IsActive = false;
            data.Movie.IsDeleted = true;
            data.Showtime.IsActive = false;
            data.Seat.IsDeleted = true;
        }, includeBooking: true);

        var response = await client.GetAsync(
            $"/api/theatres/{data.Theatre.PublicId}/bookings/{data.Booking.PublicId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(data.Booking.PublicId, body.GetProperty("bookingId").GetGuid());
        Assert.Equal(data.Seat.PublicId, body.GetProperty("seatIds")[0].GetGuid());
    }

    [Fact]
    public async Task Status_does_not_control_visibility_or_booking()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var data = await SeedAsync(factory, data =>
        {
            data.Theatre.Status = "Disabled";
            data.Screen.Status = "Disabled";
            data.Movie.Status = "Disabled";
            data.Showtime.Status = "Cancelled";
            data.Seat.Status = "Disabled";
        });

        var shows = await client.GetFromJsonAsync<JsonElement[]>($"/api/theatres/{data.Theatre.PublicId}/showtimes");
        Assert.Single(shows!);
        var booking = await client.PostAsJsonAsync($"/api/theatres/{data.Theatre.PublicId}/bookings",
            new { showtimeId = data.Showtime.PublicId, seatIds = new[] { data.Seat.PublicId } });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);
    }

    [Theory]
    [InlineData("2027-03-14", "2027-03-14T05:00:00Z", "2027-03-15T04:00:00Z")]
    [InlineData("2027-11-07", "2027-11-07T04:00:00Z", "2027-11-08T05:00:00Z")]
    public async Task Date_filter_uses_theatre_zone_and_daylight_saving_boundaries(
        string date, string startUtc, string endUtc)
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var data = await SeedAsync(factory, data =>
        {
            data.Theatre.TimeZoneId = "America/New_York";
            data.Showtime.StartsAtUtc = DateTime.Parse(startUtc).ToUniversalTime();
        });
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TheatreDbContext>();
            var end = DateTime.Parse(endUtc).ToUniversalTime();
            db.Showtimes.AddRange(
                new Showtime { ScreenId = data.Screen.Id, MovieId = data.Movie.Id, StartsAtUtc = data.Showtime.StartsAtUtc.AddTicks(-1) },
                new Showtime { ScreenId = data.Screen.Id, MovieId = data.Movie.Id, StartsAtUtc = end.AddTicks(-1) },
                new Showtime { ScreenId = data.Screen.Id, MovieId = data.Movie.Id, StartsAtUtc = end });
            await db.SaveChangesAsync();
        }

        var shows = await client.GetFromJsonAsync<JsonElement[]>(
            $"/api/theatres/{data.Theatre.PublicId}/showtimes?date={date}");
        Assert.Equal(2, shows!.Length);
        Assert.Contains(shows, show => show.GetProperty("showtimeId").GetGuid() == data.Showtime.PublicId);
        Assert.All(shows, show => Assert.EndsWith("Z", show.GetProperty("startsAtUtc").GetString()));
    }

    private static WebApplicationFactory<Program> CreateFactory()
    {
        var databaseName = Guid.NewGuid().ToString();
        return new AlphaApiFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<TheatreDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TheatreDbContext>>();
                services.AddDbContext<TheatreDbContext>(options => options.UseInMemoryDatabase(databaseName));
            }));
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Client", "test-client");
        return client;
    }

    private static async Task<FixtureData> SeedAsync(
        WebApplicationFactory<Program> factory, Action<FixtureData> configure, bool includeBooking = false)
    {
        var theatre = new Theatre { Name = "Alpha", TimeZoneId = "America/Edmonton" };
        var screen = new Screen { Name = "Screen 1", Theatre = theatre };
        var movie = new Movie { Title = "Film" };
        var showtime = new Showtime { Screen = screen, Movie = movie, StartsAtUtc = DateTime.UtcNow.AddDays(10) };
        var seat = new Seat { Label = "A1", Screen = screen };
        var booking = new Booking { Showtime = showtime, ClientId = "test-client", CreatedAtUtc = DateTime.UtcNow };
        var bookingSeat = new BookingSeat { Seat = seat, Booking = booking };
        booking.Seats.Add(bookingSeat);
        var data = new FixtureData(theatre, screen, movie, showtime, seat, booking, bookingSeat);
        configure(data);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TheatreDbContext>();
        db.AddRange(theatre, screen, movie, showtime, seat);
        if (includeBooking)
        {
            await db.SaveChangesAsync();
            bookingSeat.ShowtimeId = showtime.Id;
            db.Bookings.Add(booking);
        }
        await db.SaveChangesAsync();
        return data;
    }

    private sealed record FixtureData(
        Theatre Theatre, Screen Screen, Movie Movie, Showtime Showtime, Seat Seat, Booking Booking, BookingSeat BookingSeat);
}
