using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreBeta.Api.Migrations
{
    /// <inheritdoc />
    public partial class EnforcePublicIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "TicketOrders",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Theatres",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Seats",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Screenings",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketOrders_PublicId",
                table: "TicketOrders",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Theatres_PublicId",
                table: "Theatres",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Seats_PublicId",
                table: "Seats",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Screenings_PublicId",
                table: "Screenings",
                column: "PublicId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TicketOrders_PublicId",
                table: "TicketOrders");

            migrationBuilder.DropIndex(
                name: "IX_Theatres_PublicId",
                table: "Theatres");

            migrationBuilder.DropIndex(
                name: "IX_Seats_PublicId",
                table: "Seats");

            migrationBuilder.DropIndex(
                name: "IX_Screenings_PublicId",
                table: "Screenings");

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "TicketOrders",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26);

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Theatres",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26);

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Seats",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26);

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Screenings",
                type: "varchar(26)",
                unicode: false,
                maxLength: 26,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(26)",
                oldUnicode: false,
                oldMaxLength: 26);
        }
    }
}
