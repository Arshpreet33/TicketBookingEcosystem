using Microsoft.EntityFrameworkCore;
using TheatreBeta.Api.Data;
using TheatreBeta.Api.Features;

namespace TheatreBeta.Api.Tests;

public class ScreeningServiceTests
{
    [Fact]
    public async Task Screening_list_returns_movie_and_screen_public_ids_for_the_requested_theatre()
    {
        var options = new DbContextOptionsBuilder<TheatreDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new TheatreDbContext(options);
        var theatre = new Theatre { Name = "Beta", TimeZoneId = "America/Edmonton" };
        var screen = new Screen { Name = "Screen 1", Theatre = theatre };
        var movie = new Movie { Title = "Film", RuntimeMinutes = 90 };
        var screening = new Screening
        {
            Screen = screen, Movie = movie, StartsAtUtc = DateTimeOffset.UtcNow.AddDays(1)
        };
        var otherTheatre = new Theatre { Name = "Other", TimeZoneId = "America/Edmonton" };
        db.Screenings.AddRange(screening, new Screening
        {
            Screen = new Screen { Name = "Other Screen", Theatre = otherTheatre },
            Movie = movie,
            StartsAtUtc = DateTimeOffset.UtcNow.AddDays(1)
        });
        await db.SaveChangesAsync();

        var result = await new BookingService(db).GetScreeningsAsync(theatre.PublicId, null, 1, 100, default);

        var item = Assert.Single(result!);
        Assert.Equal(screening.PublicId, item.ScreeningId);
        Assert.Equal(movie.PublicId, item.MovieId);
        Assert.Equal(screen.PublicId, item.ScreenId);
        Assert.Equal(movie.Title, item.FilmTitle);
        Assert.Equal(screen.Name, item.Screen);
    }
}
