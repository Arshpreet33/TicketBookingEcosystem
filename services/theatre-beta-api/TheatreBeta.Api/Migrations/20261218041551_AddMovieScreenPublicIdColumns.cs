using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreBeta.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMovieScreenPublicIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                table: "Screens",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                table: "Movies",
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
                table: "Screens");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Movies");
        }
    }
}
