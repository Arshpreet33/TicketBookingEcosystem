using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreAlpha.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PublicId",
                table: "Theatres",
                type: "uuid",
                nullable: false,
                defaultValueSql: "uuidv7()");

            migrationBuilder.AddColumn<Guid>(
                name: "PublicId",
                table: "Showtimes",
                type: "uuid",
                nullable: false,
                defaultValueSql: "uuidv7()");

            migrationBuilder.AddColumn<Guid>(
                name: "PublicId",
                table: "Seats",
                type: "uuid",
                nullable: false,
                defaultValueSql: "uuidv7()");

            migrationBuilder.AddColumn<Guid>(
                name: "PublicId",
                table: "Bookings",
                type: "uuid",
                nullable: false,
                defaultValueSql: "uuidv7()");

            migrationBuilder.CreateIndex(
                name: "IX_Theatres_PublicId",
                table: "Theatres",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Showtimes_PublicId",
                table: "Showtimes",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Seats_PublicId",
                table: "Seats",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_PublicId",
                table: "Bookings",
                column: "PublicId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Theatres_PublicId",
                table: "Theatres");

            migrationBuilder.DropIndex(
                name: "IX_Showtimes_PublicId",
                table: "Showtimes");

            migrationBuilder.DropIndex(
                name: "IX_Seats_PublicId",
                table: "Seats");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_PublicId",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Theatres");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Showtimes");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Seats");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Bookings");
        }
    }
}
