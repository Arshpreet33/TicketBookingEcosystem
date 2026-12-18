using TheatreBeta.Api.Data;

namespace TheatreBeta.Api.Features;

internal static class ScreeningQueries
{
    public static IQueryable<Screening> VisibleToClients(this IQueryable<Screening> screenings) =>
        screenings.Where(s => s.IsActive && !s.IsDeleted &&
            s.Movie.IsActive && !s.Movie.IsDeleted &&
            s.Screen.IsActive && !s.Screen.IsDeleted &&
            s.Screen.Theatre.IsActive && !s.Screen.Theatre.IsDeleted);
}
