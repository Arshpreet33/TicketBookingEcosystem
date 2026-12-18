using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreAlpha.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMovieAndScreenPublicIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PublicId",
                table: "Screens",
                type: "uuid",
                nullable: false,
                defaultValueSql: "uuidv7()");

            migrationBuilder.AddColumn<Guid>(
                name: "PublicId",
                table: "Movies",
                type: "uuid",
                nullable: false,
                defaultValueSql: "uuidv7()");

            migrationBuilder.CreateIndex(
                name: "IX_Screens_PublicId",
                table: "Screens",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Movies_PublicId",
                table: "Movies",
                column: "PublicId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Screens_PublicId",
                table: "Screens");

            migrationBuilder.DropIndex(
                name: "IX_Movies_PublicId",
                table: "Movies");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Screens");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Movies");
        }
    }
}
