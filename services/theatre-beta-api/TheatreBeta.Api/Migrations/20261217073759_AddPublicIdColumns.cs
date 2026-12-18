using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreBeta.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                table: "TicketOrders",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                table: "Theatres",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                table: "Seats",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                table: "Screenings",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "TicketOrders");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Theatres");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Seats");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Screenings");
        }
    }
}
