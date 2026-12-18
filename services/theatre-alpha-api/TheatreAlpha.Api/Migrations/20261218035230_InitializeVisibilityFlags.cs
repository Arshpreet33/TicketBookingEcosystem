using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreAlpha.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitializeVisibilityFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "Theatres", "Screens", "Seats", "Movies", "Showtimes", "Bookings", "BookingSeats" })
            {
                migrationBuilder.Sql(
                    $"UPDATE \"{table}\" SET \"IsActive\" = TRUE, \"IsDeleted\" = FALSE " +
                    "WHERE \"IsActive\" IS DISTINCT FROM TRUE OR \"IsDeleted\" IS DISTINCT FROM FALSE;");
            }
        }
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("The original visibility flags cannot be recovered; restore a backup instead.");
        }
    }
}
