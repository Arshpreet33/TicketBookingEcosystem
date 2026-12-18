using Microsoft.EntityFrameworkCore;
using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Features;

public static class ShowtimeEndpoints
{
    public static void MapShowtimeEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/showtimes", async (Guid theatreId, DateOnly? date, int? page, int? pageSize,
            TheatreDbContext db, CancellationToken ct) =>
        {
            var actualPage = page ?? 1;
            var size = pageSize ?? 100;
            if (actualPage < 1 || size is < 1 or > 500 || (long)(actualPage - 1) * size > int.MaxValue)
                return Results.BadRequest("Page must be positive and pageSize must be between 1 and 500.");
            if (date == DateOnly.MaxValue)
                return Results.BadRequest("The requested date is out of range.");
            var timeZoneId = await db.Theatres.AsNoTracking()
                .Where(t => t.PublicId == theatreId && t.IsActive && !t.IsDeleted)
                .Select(t => t.TimeZoneId)
                .SingleOrDefaultAsync(ct);
            if (timeZoneId is null)
                return Results.NotFound("Theatre not found.");
            var query = db.Showtimes.AsNoTracking().VisibleToClients()
                .Where(s => s.Screen.Theatre.PublicId == theatreId);
            if (date.HasValue)
            {
                var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                var start = TimeZoneInfo.ConvertTimeToUtc(date.Value.ToDateTime(TimeOnly.MinValue), zone);
                var end = TimeZoneInfo.ConvertTimeToUtc(date.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
                query = query.Where(s => s.StartsAtUtc >= start && s.StartsAtUtc < end);
            }
            var result = await query.OrderBy(s => s.StartsAtUtc).ThenBy(s => s.Id)
                .Skip((actualPage - 1) * size).Take(size)
                .Select(s => new { ShowtimeId = s.PublicId, MovieId = s.Movie.PublicId,
                    Movie = s.Movie.Title, s.Movie.RuntimeMinutes, ScreenId = s.Screen.PublicId,
                    Screen = s.Screen.Name, s.StartsAtUtc }).ToListAsync(ct);
            return Results.Ok(result);
        }).WithSummary("List showtimes for a theatre");

        api.MapGet("/showtimes/{showtimeId:guid}/seats",
            async (Guid theatreId, Guid showtimeId, TheatreDbContext db, CancellationToken ct) =>
        {
            var showtime = await db.Showtimes.AsNoTracking().VisibleToClients()
                .Where(s => s.PublicId == showtimeId && s.Screen.Theatre.PublicId == theatreId)
                .Select(s => new { s.Id, s.ScreenId })
                .SingleOrDefaultAsync(ct);
            if (showtime is null) return Results.NotFound();
            var seats = await db.Seats.AsNoTracking()
                .Where(s => s.ScreenId == showtime.ScreenId && s.IsActive && !s.IsDeleted)
                .OrderBy(s => s.Label)
                .Select(s => new { SeatId = s.PublicId, s.Label, Available = !db.BookingSeats
                    .Any(b => b.ShowtimeId == showtime.Id && b.SeatId == s.Id) }).ToListAsync(ct);
            return Results.Ok(seats);
        }).WithSummary("List seats for a theatre showtime");
    }
}
