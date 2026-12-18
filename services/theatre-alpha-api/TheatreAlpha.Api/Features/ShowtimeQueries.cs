using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Features;

internal static class ShowtimeQueries
{
    public static IQueryable<Showtime> VisibleToClients(this IQueryable<Showtime> showtimes) =>
        showtimes.Where(s => s.IsActive && !s.IsDeleted &&
            s.Movie.IsActive && !s.Movie.IsDeleted &&
            s.Screen.IsActive && !s.Screen.IsDeleted &&
            s.Screen.Theatre.IsActive && !s.Screen.Theatre.IsDeleted);
}
