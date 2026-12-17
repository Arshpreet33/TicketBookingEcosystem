using Microsoft.EntityFrameworkCore;

namespace TheatreBeta.Api.Data;

public static class SeedData
{
    public static IReadOnlyList<(int Screen, TimeOnly Time, int Movie)> Schedule { get; } =
    [
        (1, new(8, 0), 1), (1, new(10, 15), 2), (1, new(12, 30), 3),
        (1, new(14, 45), 0), (1, new(17, 0), 1), (1, new(19, 15), 3),
        (2, new(8, 10), 2), (2, new(10, 25), 3), (2, new(12, 40), 1),
        (2, new(14, 55), 0), (2, new(17, 10), 2), (2, new(19, 25), 1),
        (3, new(8, 20), 3), (3, new(10, 35), 2), (3, new(12, 50), 0),
        (3, new(15, 5), 1), (3, new(17, 20), 3),
        (4, new(8, 30), 1), (4, new(10, 45), 3), (4, new(13, 0), 2),
        (4, new(15, 15), 0), (4, new(17, 30), 4)
    ];

    public static async Task SeedAsync(TheatreDbContext db, DateOnly date, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var theatre = await db.Theatres.SingleOrDefaultAsync(t => t.Name == "Theatre Beta", ct);
        if (theatre is null)
        {
            theatre = new Theatre { Name = "Theatre Beta", TimeZoneId = "America/Edmonton" };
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
        for (var number = 1; number <= 4; number++)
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
        var existingShows = await db.Screenings.Include(s => s.Movie)
            .Where(s => screenIds.Contains(s.ScreenId)).ToListAsync(ct);
        foreach (var (screenNumber, time, movieIndex) in Schedule)
        {
            var local = date.ToDateTime(time, DateTimeKind.Unspecified);
            var utc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
            var screen = screens[screenNumber - 1];
            var existing = existingShows.SingleOrDefault(s => s.ScreenId == screen.Id && s.StartsAtUtc == utc);
            if (existing is not null && existing.MovieId != movies[movieIndex].Id)
                throw new InvalidOperationException($"Conflicting screening on {screen.Name} at {local}.");
            if (existing is not null) continue;

            var endWithTurnover = utc.AddMinutes(movies[movieIndex].RuntimeMinutes + 15);
            if (existingShows.Any(s => s.ScreenId == screen.Id &&
                utc < s.StartsAtUtc.AddMinutes(s.Movie.RuntimeMinutes + 15) && s.StartsAtUtc < endWithTurnover))
                throw new InvalidOperationException($"Overlapping screening on {screen.Name} at {local}.");
            var screening = new Screening { ScreenId = screen.Id, MovieId = movies[movieIndex].Id,
                Movie = movies[movieIndex], StartsAtUtc = utc, EndsAtUtc = utc.AddMinutes(movies[movieIndex].RuntimeMinutes),
                Status = "Scheduled" };
            db.Screenings.Add(screening);
            existingShows.Add(screening);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
