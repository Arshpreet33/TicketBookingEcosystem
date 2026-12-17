using Microsoft.EntityFrameworkCore;

namespace TheatreAlpha.Api.Data;

public static class SeedData
{
    public static IReadOnlyList<(int Screen, TimeOnly Time, int Movie)> Schedule { get; } =
    [
        (1, new(8, 0), 0), (1, new(10, 15), 1), (1, new(12, 30), 2), (1, new(14, 45), 0),
        (1, new(17, 0), 3), (1, new(19, 15), 0), (1, new(21, 30), 1),
        (2, new(8, 10), 2), (2, new(10, 25), 0), (2, new(12, 40), 1), (2, new(14, 55), 3),
        (2, new(17, 10), 0), (2, new(19, 25), 2), (2, new(21, 40), 1),
        (3, new(8, 20), 4), (3, new(10, 35), 1), (3, new(12, 50), 2),
        (3, new(15, 5), 0), (3, new(17, 20), 3), (3, new(19, 35), 4)
    ];

    public static async Task SeedAsync(TheatreDbContext db, DateOnly date, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var theatre = await db.Theatres.SingleOrDefaultAsync(t => t.Name == "Theatre Alpha", ct);
        if (theatre is null)
        {
            theatre = new Theatre { Name = "Theatre Alpha", TimeZoneId = "America/Edmonton" };
            db.Theatres.Add(theatre);
            await db.SaveChangesAsync(ct);
        }
        var zone = TimeZoneInfo.FindSystemTimeZoneById(theatre.TimeZoneId);
        var movieData = new (string Title, int Runtime)[]
        {
            ("The Last Lantern", 90), ("River Run", 100), ("Beyond the Pines", 110),
            ("Night Signal", 120), ("Paper Skies", 105)
        };
        var movies = new List<Movie>();
        foreach (var (title, runtime) in movieData)
        {
            var movie = await db.Movies.SingleOrDefaultAsync(m => m.Title == title, ct);
            if (movie is null)
            {
                movie = new Movie { Title = title, RuntimeMinutes = runtime };
                db.Movies.Add(movie);
            }
            else if (movie.RuntimeMinutes != runtime)
                throw new InvalidOperationException($"Unexpected runtime for {title}.");
            movies.Add(movie);
        }
        var screens = new List<Screen>();
        for (var number = 1; number <= 3; number++)
        {
            var name = $"Screen {number}";
            var screen = await db.Screens.SingleOrDefaultAsync(s => s.TheatreId == theatre.Id && s.Name == name, ct);
            if (screen is null)
            {
                screen = new Screen { TheatreId = theatre.Id, Name = name };
                db.Screens.Add(screen);
            }
            screens.Add(screen);
        }
        await db.SaveChangesAsync(ct);
        foreach (var screen in screens)
        {
            var labels = await db.Seats.Where(s => s.ScreenId == screen.Id).Select(s => s.Label).ToListAsync(ct);
            for (var row = 'A'; row <= 'E'; row++)
                for (var seat = 1; seat <= 10; seat++)
                {
                    var label = $"{row}{seat}";
                    if (!labels.Contains(label))
                        db.Seats.Add(new Seat { ScreenId = screen.Id, Label = label, Row = row.ToString(), Number = seat });
                }
        }
        var screenIds = screens.Select(screen => screen.Id).ToArray();
        var existingShows = await db.Showtimes.Include(s => s.Movie)
            .Where(s => screenIds.Contains(s.ScreenId))
            .ToListAsync(ct);
        foreach (var (screenNumber, time, movieIndex) in Schedule)
        {
            var local = date.ToDateTime(time, DateTimeKind.Unspecified);
            var utc = TimeZoneInfo.ConvertTimeToUtc(local, zone);
            var screen = screens[screenNumber - 1];
            var existing = existingShows.SingleOrDefault(s => s.ScreenId == screen.Id && s.StartsAtUtc == utc);
            if (existing is not null && existing.MovieId != movies[movieIndex].Id)
                throw new InvalidOperationException($"Conflicting showtime on {screen.Name} at {local}.");
            if (existing is not null) continue;

            var endWithTurnover = utc.AddMinutes(movies[movieIndex].RuntimeMinutes + 15);
            if (existingShows.Any(s => s.ScreenId == screen.Id &&
                utc < s.StartsAtUtc.AddMinutes(s.Movie.RuntimeMinutes + 15) && s.StartsAtUtc < endWithTurnover))
                throw new InvalidOperationException($"Overlapping showtime on {screen.Name} at {local}.");
            var showtime = new Showtime { ScreenId = screen.Id, MovieId = movies[movieIndex].Id,
                Movie = movies[movieIndex], StartsAtUtc = utc, EndsAtUtc = utc.AddMinutes(movies[movieIndex].RuntimeMinutes),
                Status = "Scheduled" };
            db.Showtimes.Add(showtime);
            existingShows.Add(showtime);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
