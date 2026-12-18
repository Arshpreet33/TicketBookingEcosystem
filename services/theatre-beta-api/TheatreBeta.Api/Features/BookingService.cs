using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheatreBeta.Api.Data;

namespace TheatreBeta.Api.Features;

public interface IBookingService
{
    Task<IReadOnlyList<TheatreResponse>> GetTheatresAsync(CancellationToken ct);
    Task<IReadOnlyList<ScreeningResponse>?> GetScreeningsAsync(
        string theatreId, DateOnly? date, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<SeatResponse>?> GetAvailabilityAsync(
        string theatreId, string screeningId, CancellationToken ct);
    Task<CreateOrderResult> CreateOrderAsync(
        string theatreId, string screeningId, string[] seatIds, string clientId, CancellationToken ct);
    Task<OrderResponse?> GetOrderAsync(string theatreId, string id, string clientId, CancellationToken ct);
}

public sealed class BookingService(TheatreDbContext db) : IBookingService
{
    public async Task<IReadOnlyList<TheatreResponse>> GetTheatresAsync(CancellationToken ct) =>
        await db.Theatres.AsNoTracking().Where(t => t.IsActive && !t.IsDeleted).OrderBy(t => t.Name)
            .Select(t => new TheatreResponse(t.PublicId, t.Name, t.City, t.Address))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ScreeningResponse>?> GetScreeningsAsync(
        string theatreId, DateOnly? date, int page, int pageSize, CancellationToken ct)
    {
        if (!await db.Theatres.AnyAsync(t => t.PublicId == theatreId && t.IsActive && !t.IsDeleted, ct)) return null;
        var query = db.Screenings.AsNoTracking().VisibleToClients().Where(s => s.Screen.Theatre.PublicId == theatreId);
        if (date.HasValue)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");
            var start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(date.Value.ToDateTime(TimeOnly.MinValue), zone));
            var end = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(date.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone));
            query = query.Where(s => s.StartsAtUtc >= start && s.StartsAtUtc < end);
        }
        return await query.OrderBy(s => s.StartsAtUtc).ThenBy(s => s.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new ScreeningResponse(s.PublicId, s.Movie.Title, s.Movie.RuntimeMinutes,
                s.Screen.Name, s.StartsAtUtc, s.Movie.PublicId, s.Screen.PublicId)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SeatResponse>?> GetAvailabilityAsync(
        string theatreId, string screeningId, CancellationToken ct)
    {
        var screening = await db.Screenings.AsNoTracking().VisibleToClients()
            .Where(s => s.PublicId == screeningId && s.Screen.Theatre.PublicId == theatreId)
            .Select(s => new { s.Id, s.ScreenId })
            .SingleOrDefaultAsync(ct);
        if (screening is null) return null;
        return await db.Seats.AsNoTracking()
            .Where(s => s.ScreenId == screening.ScreenId && s.IsActive && !s.IsDeleted).OrderBy(s => s.Label)
            .Select(s => new SeatResponse(s.PublicId, s.Label,
                !db.TicketSeats.Any(t => t.ScreeningId == screening.Id && t.SeatId == s.Id))).ToListAsync(ct);
    }

    public async Task<CreateOrderResult> CreateOrderAsync(
        string theatreId, string screeningId, string[] seatIds, string clientId, CancellationToken ct)
    {
        var screening = await db.Screenings.AsNoTracking().VisibleToClients()
            .Where(s => s.PublicId == screeningId && s.Screen.Theatre.PublicId == theatreId)
            .Select(s => new { s.Id, s.PublicId, s.ScreenId, s.StartsAtUtc })
            .SingleOrDefaultAsync(ct);
        if (screening is null) return new(CreateOrderStatus.NotFound);
        if (screening.StartsAtUtc <= DateTimeOffset.UtcNow) return new(CreateOrderStatus.Started);

        var seats = await db.Seats.AsNoTracking()
            .Where(s => s.ScreenId == screening.ScreenId && s.IsActive && !s.IsDeleted && seatIds.Contains(s.PublicId))
            .Select(s => new { s.Id, s.PublicId })
            .ToListAsync(ct);
        if (seats.Count != seatIds.Length) return new(CreateOrderStatus.InvalidSeats);

        var order = new TicketOrder
        {
            ScreeningId = screening.Id,
            ClientId = clientId,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            Status = "Confirmed"
        };
        foreach (var seat in seats)
            order.Seats.Add(new TicketSeat { ScreeningId = screening.Id, SeatId = seat.Id });
        db.TicketOrders.Add(order);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql &&
            sql.Message.Contains("UX_TicketSeats_Screening_Seat", StringComparison.Ordinal))
        {
            return new(CreateOrderStatus.SeatUnavailable);
        }
        return new(CreateOrderStatus.Created,
            new OrderResponse(order.PublicId, screening.PublicId, order.CreatedAtUtc, seats.Select(s => s.PublicId).ToArray()));
    }

    public Task<OrderResponse?> GetOrderAsync(string theatreId, string id, string clientId, CancellationToken ct) =>
        db.TicketOrders.AsNoTracking().Where(o => o.PublicId == id && o.ClientId == clientId &&
            o.Screening.Screen.Theatre.PublicId == theatreId)
            .Select(o => new OrderResponse(o.PublicId, o.Screening.PublicId, o.CreatedAtUtc,
                o.Seats.Select(s => s.Seat.PublicId).ToArray()))
            .SingleOrDefaultAsync(ct);
}

public enum CreateOrderStatus { Created, NotFound, Started, InvalidSeats, SeatUnavailable }
public sealed record CreateOrderResult(CreateOrderStatus Status, OrderResponse? Order = null);

/// <summary>A theatre and its public identifier.</summary>
public sealed record TheatreResponse(string TheatreId, string Name, string City, string Address);
/// <summary>Movie screening information.</summary>
public sealed record ScreeningResponse(
    string ScreeningId, string FilmTitle, int DurationMinutes, string Screen, DateTimeOffset StartsAtUtc,
    string MovieId, string ScreenId);
/// <summary>Seat availability for one screening.</summary>
public sealed record SeatResponse(string SeatId, string SeatLabel, bool IsAvailable);
/// <summary>A confirmed ticket order.</summary>
public sealed record OrderResponse(string OrderId, string ScreeningId, DateTimeOffset CreatedAtUtc, string[] SeatIds);
