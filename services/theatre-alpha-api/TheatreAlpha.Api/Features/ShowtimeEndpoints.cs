using Microsoft.EntityFrameworkCore;
using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Features;

public static class ShowtimeEndpoints
{
    public static void MapShowtimeEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/showtimes", async (TheatreDbContext db, CancellationToken ct) =>
            await db.Showtimes.AsNoTracking().OrderBy(s => s.StartsAtUtc)
                .Select(s => new { s.Id, Movie = s.Movie.Title, s.Movie.RuntimeMinutes,
                    Screen = s.Screen.Name, s.StartsAtUtc }).ToListAsync(ct));

        api.MapGet("/showtimes/{id:int}/seats", async (int id, TheatreDbContext db, CancellationToken ct) =>
        {
            var screenId = await db.Showtimes.Where(s => s.Id == id)
                .Select(s => (int?)s.ScreenId).SingleOrDefaultAsync(ct);
            if (screenId is null) return Results.NotFound();
            var seats = await db.Seats.AsNoTracking().Where(s => s.ScreenId == screenId)
                .OrderBy(s => s.Label)
                .Select(s => new { s.Id, s.Label, Available = !db.BookingSeats
                    .Any(b => b.ShowtimeId == id && b.SeatId == s.Id) }).ToListAsync(ct);
            return Results.Ok(seats);
        });
    }
}
