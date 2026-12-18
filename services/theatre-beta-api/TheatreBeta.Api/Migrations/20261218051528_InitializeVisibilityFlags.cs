using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreBeta.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitializeVisibilityFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "Theatres", "Screens", "Seats", "Movies", "Screenings", "TicketOrders", "TicketSeats" })
            {
                migrationBuilder.Sql(
                    $"UPDATE [dbo].[{table}] SET [IsActive] = 1, [IsDeleted] = 0 " +
                    "WHERE [IsActive] <> 1 OR [IsDeleted] <> 0;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("The original visibility flags cannot be recovered; restore a backup instead.");
        }
    }
}
