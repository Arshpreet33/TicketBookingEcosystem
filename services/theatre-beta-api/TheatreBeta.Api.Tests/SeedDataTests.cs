using TheatreBeta.Api.Data;

namespace TheatreBeta.Api.Tests;

public class SeedDataTests
{
    [Fact]
    public void Schedule_has_expected_movie_counts_and_turnover()
    {
        var runtimes = new[] { 90, 100, 110, 120, 105 };
        Assert.Equal(22, SeedData.Schedule.Count);
        Assert.Equal(new[] { 4, 6, 5, 6, 1 },
            Enumerable.Range(0, 5).Select(movie => SeedData.Schedule.Count(show => show.Movie == movie)));
        Assert.Equal(4, SeedData.Schedule.Select(show => show.Screen).Distinct().Count());
        foreach (var screen in SeedData.Schedule.GroupBy(show => show.Screen))
        {
            var shows = screen.OrderBy(show => show.Time).ToArray();
            for (var i = 1; i < shows.Length; i++)
                Assert.True(shows[i].Time.ToTimeSpan() - shows[i - 1].Time.ToTimeSpan()
                    >= TimeSpan.FromMinutes(runtimes[shows[i - 1].Movie] + 15));
        }
    }
}
