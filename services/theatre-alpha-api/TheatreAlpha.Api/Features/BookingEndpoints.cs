using Microsoft.EntityFrameworkCore;
using Npgsql;
using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Features;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/bookings", async (Guid theatreId, CreateBookingRequest request, HttpContext http,
            TheatreDbContext db, CancellationToken ct) =>
        {
            var clientId = http.User.FindFirst("azp")?.Value;
            if (string.IsNullOrWhiteSpace(clientId)) return Results.Forbid();
            if (request.SeatIds is null || request.SeatIds.Length == 0 ||
                request.ShowtimeId == Guid.Empty || request.SeatIds.Any(id => id == Guid.Empty) ||
                request.SeatIds.Distinct().Count() != request.SeatIds.Length)
                return Results.BadRequest("Provide a showtime public ID and one or more distinct seat public IDs.");

            var showtime = await db.Showtimes.AsNoTracking().VisibleToClients()
                .Where(s => s.PublicId == request.ShowtimeId && s.Screen.Theatre.PublicId == theatreId)
                .Select(s => new { s.Id, s.PublicId, s.ScreenId, s.StartsAtUtc })
                .SingleOrDefaultAsync(ct);
            if (showtime is null) return Results.NotFound("Showtime not found.");
            if (showtime.StartsAtUtc <= DateTime.UtcNow) return Results.BadRequest("The showtime has already started.");

            var seats = await db.Seats.AsNoTracking()
                .Where(s => s.ScreenId == showtime.ScreenId && s.IsActive && !s.IsDeleted &&
                    request.SeatIds.Contains(s.PublicId))
                .Select(s => new { s.Id, s.PublicId })
                .ToListAsync(ct);
            if (seats.Count != request.SeatIds.Length)
                return Results.BadRequest("All seats must belong to the showtime's screen.");

            var booking = new Booking { ShowtimeId = showtime.Id, ClientId = clientId, CreatedAtUtc = DateTime.UtcNow, Status = "Confirmed" };
            foreach (var seat in seats)
                booking.Seats.Add(new BookingSeat { ShowtimeId = showtime.Id, SeatId = seat.Id });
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
            return Results.Created($"/api/theatres/{theatreId}/bookings/{booking.PublicId}",
                new { BookingId = booking.PublicId, TheatreId = theatreId, ShowtimeId = showtime.PublicId,
                    SeatIds = seats.Select(s => s.PublicId) });
        });

        api.MapGet("/bookings/{bookingId:guid}",
            async (Guid theatreId, Guid bookingId, HttpContext http, TheatreDbContext db, CancellationToken ct) =>
        {
            var clientId = http.User.FindFirst("azp")?.Value;
            if (string.IsNullOrWhiteSpace(clientId)) return Results.Forbid();
            var booking = await db.Bookings.AsNoTracking()
                .Where(b => b.PublicId == bookingId && b.ClientId == clientId &&
                    b.Showtime.Screen.Theatre.PublicId == theatreId)
                .Select(b => new { BookingId = b.PublicId, ShowtimeId = b.Showtime.PublicId,
                    b.CreatedAtUtc, SeatIds = b.Seats.Select(s => s.Seat.PublicId).ToArray() })
                .SingleOrDefaultAsync(ct);
            return booking is null ? Results.NotFound() : Results.Ok(booking);
        });
    }
}

public record CreateBookingRequest(Guid ShowtimeId, Guid[]? SeatIds);
