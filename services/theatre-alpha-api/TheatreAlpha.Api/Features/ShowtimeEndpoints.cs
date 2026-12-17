using Microsoft.EntityFrameworkCore;
using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Features;

public static class ShowtimeEndpoints
{
    public static void MapShowtimeEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/showtimes", async (DateOnly? date, int? page, int? pageSize, TheatreDbContext db, CancellationToken ct) =>
        {
            var actualPage = page ?? 1;
            var size = pageSize ?? 100;
            if (actualPage < 1 || size is < 1 or > 500 || (long)(actualPage - 1) * size > int.MaxValue)
                return Results.BadRequest("Page must be positive and pageSize must be between 1 and 500.");
            if (date == DateOnly.MaxValue)
                return Results.BadRequest("The requested date is out of range.");
            var query = db.Showtimes.AsNoTracking();
            if (date.HasValue)
            {
                var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");
                var start = TimeZoneInfo.ConvertTimeToUtc(date.Value.ToDateTime(TimeOnly.MinValue), zone);
                var end = TimeZoneInfo.ConvertTimeToUtc(date.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
                query = query.Where(s => s.StartsAtUtc >= start && s.StartsAtUtc < end);
            }
            var result = await query.OrderBy(s => s.StartsAtUtc).ThenBy(s => s.Id)
                .Skip((actualPage - 1) * size).Take(size)
                .Select(s => new { s.Id, Movie = s.Movie.Title, s.Movie.RuntimeMinutes,
                    Screen = s.Screen.Name, s.StartsAtUtc }).ToListAsync(ct);
            return Results.Ok(result);
        });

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
