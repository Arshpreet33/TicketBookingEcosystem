using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheatreBeta.Api.Data;

namespace TheatreBeta.Api.Features;

public interface IBookingService
{
    Task<IReadOnlyList<ScreeningResponse>> GetScreeningsAsync(DateOnly? date, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<SeatResponse>?> GetAvailabilityAsync(int screeningId, CancellationToken ct);
    Task<CreateOrderResult> CreateOrderAsync(int screeningId, int[] seatIds, string clientId, CancellationToken ct);
    Task<OrderResponse?> GetOrderAsync(int id, string clientId, CancellationToken ct);
}

public sealed class BookingService(TheatreDbContext db) : IBookingService
{
    public async Task<IReadOnlyList<ScreeningResponse>> GetScreeningsAsync(DateOnly? date, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Screenings.AsNoTracking();
        if (date.HasValue)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");
            var start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(date.Value.ToDateTime(TimeOnly.MinValue), zone));
            var end = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(date.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone));
            query = query.Where(s => s.StartsAtUtc >= start && s.StartsAtUtc < end);
        }
        return await query.OrderBy(s => s.StartsAtUtc).ThenBy(s => s.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new ScreeningResponse(s.Id, s.Movie.Title, s.Movie.RuntimeMinutes,
                s.Screen.Name, s.StartsAtUtc)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SeatResponse>?> GetAvailabilityAsync(int screeningId, CancellationToken ct)
    {
        var screenId = await db.Screenings.Where(s => s.Id == screeningId)
            .Select(s => (int?)s.ScreenId).SingleOrDefaultAsync(ct);
        if (screenId is null) return null;
        return await db.Seats.AsNoTracking().Where(s => s.ScreenId == screenId).OrderBy(s => s.Label)
            .Select(s => new SeatResponse(s.Id, s.Label,
                !db.TicketSeats.Any(t => t.ScreeningId == screeningId && t.SeatId == s.Id))).ToListAsync(ct);
    }

    public async Task<CreateOrderResult> CreateOrderAsync(int screeningId, int[] seatIds, string clientId, CancellationToken ct)
    {
        var screening = await db.Screenings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == screeningId, ct);
        if (screening is null) return new(CreateOrderStatus.NotFound);
        if (screening.StartsAtUtc <= DateTimeOffset.UtcNow) return new(CreateOrderStatus.Started);
        if (await db.Seats.CountAsync(s => s.ScreenId == screening.ScreenId && seatIds.Contains(s.Id), ct) != seatIds.Length)
            return new(CreateOrderStatus.InvalidSeats);
        var order = new TicketOrder { ScreeningId = screeningId, ClientId = clientId, CreatedAtUtc = DateTimeOffset.UtcNow, Status = "Confirmed" };
        foreach (var seatId in seatIds)
            order.Seats.Add(new TicketSeat { ScreeningId = screeningId, SeatId = seatId });
        db.TicketOrders.Add(order);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql &&
            sql.Message.Contains("UX_TicketSeats_Screening_Seat", StringComparison.Ordinal))
        {
            return new(CreateOrderStatus.SeatUnavailable);
        }
        return new(CreateOrderStatus.Created, new OrderResponse(order.Id, screeningId, order.CreatedAtUtc, seatIds));
    }

    public Task<OrderResponse?> GetOrderAsync(int id, string clientId, CancellationToken ct) =>
        db.TicketOrders.AsNoTracking().Where(o => o.Id == id && o.ClientId == clientId)
            .Select(o => new OrderResponse(o.Id, o.ScreeningId, o.CreatedAtUtc, o.Seats.Select(s => s.SeatId).ToArray()))
            .SingleOrDefaultAsync(ct);
}

public enum CreateOrderStatus { Created, NotFound, Started, InvalidSeats, SeatUnavailable }
public sealed record CreateOrderResult(CreateOrderStatus Status, OrderResponse? Order = null);

/// <summary>Movie screening information.</summary>
public sealed record ScreeningResponse(int ScreeningId, string FilmTitle, int DurationMinutes, string Screen, DateTimeOffset StartsAtUtc);
/// <summary>Seat availability for a screening.</summary>
public sealed record SeatResponse(int SeatId, string SeatLabel, bool IsAvailable);
/// <summary>A confirmed ticket order.</summary>
public sealed record OrderResponse(int OrderId, int ScreeningId, DateTimeOffset CreatedAtUtc, int[] SeatIds);
