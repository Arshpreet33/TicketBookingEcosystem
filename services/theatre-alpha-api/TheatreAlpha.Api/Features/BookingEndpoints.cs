using Microsoft.EntityFrameworkCore;
using Npgsql;
using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Features;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/bookings", async (CreateBookingRequest request, HttpContext http,
            TheatreDbContext db, CancellationToken ct) =>
        {
            var clientId = http.User.FindFirst("azp")?.Value;
            if (string.IsNullOrWhiteSpace(clientId)) return Results.Forbid();
            if (request.SeatIds is null || request.SeatIds.Length == 0 ||
                request.SeatIds.Any(id => id <= 0) || request.SeatIds.Distinct().Count() != request.SeatIds.Length)
                return Results.BadRequest("Provide one or more distinct seat IDs.");

            var showtime = await db.Showtimes.AsNoTracking().SingleOrDefaultAsync(s => s.Id == request.ShowtimeId, ct);
            if (showtime is null) return Results.NotFound("Showtime not found.");
            if (showtime.StartsAtUtc <= DateTime.UtcNow) return Results.BadRequest("The showtime has already started.");

            var count = await db.Seats.CountAsync(s => s.ScreenId == showtime.ScreenId && request.SeatIds.Contains(s.Id), ct);
            if (count != request.SeatIds.Length) return Results.BadRequest("All seats must belong to the showtime's screen.");

            var booking = new Booking { ShowtimeId = showtime.Id, ClientId = clientId, CreatedAtUtc = DateTime.UtcNow, Status = "Confirmed" };
            foreach (var seatId in request.SeatIds)
                booking.Seats.Add(new BookingSeat { ShowtimeId = showtime.Id, SeatId = seatId });
            db.Bookings.Add(booking);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_booking_seats_showtime_seat" })
            {
                return Results.Conflict("One or more seats are already booked.");
            }
            return Results.Created($"/api/bookings/{booking.Id}", new { booking.Id, booking.ShowtimeId, request.SeatIds });
        });

        api.MapGet("/bookings/{id:int}", async (int id, HttpContext http, TheatreDbContext db, CancellationToken ct) =>
        {
            var clientId = http.User.FindFirst("azp")?.Value;
            if (string.IsNullOrWhiteSpace(clientId)) return Results.Forbid();
            var booking = await db.Bookings.AsNoTracking().Where(b => b.Id == id && b.ClientId == clientId)
                .Select(b => new { b.Id, b.ShowtimeId, b.CreatedAtUtc, SeatIds = b.Seats.Select(s => s.SeatId).ToArray() })
                .SingleOrDefaultAsync(ct);
            return booking is null ? Results.NotFound() : Results.Ok(booking);
        });
    }
}

public record CreateBookingRequest(int ShowtimeId, int[]? SeatIds);
