using Microsoft.EntityFrameworkCore;
using TheatreAlpha.Api.Data;

namespace TheatreAlpha.Api.Features;

public static class TheatreEndpoints
{
    public static void MapTheatreEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/theatres", async (TheatreDbContext db, CancellationToken ct) =>
            await db.Theatres.AsNoTracking()
                .Where(t => t.IsActive && !t.IsDeleted)
                .OrderBy(t => t.Name)
                .Select(t => new { TheatreId = t.PublicId, t.Name, t.Address, t.City })
                .ToListAsync(ct))
            .WithSummary("List theatres and their public IDs");
    }
}
