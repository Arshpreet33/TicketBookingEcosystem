using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheatreBeta.Api.Migrations
{
    /// <inheritdoc />
    public partial class EnforceMovieScreenPublicIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [dbo].[Screens] WHERE [PublicId] IS NULL)
                   OR EXISTS (SELECT 1 FROM [dbo].[Movies] WHERE [PublicId] IS NULL)
                    THROW 51000, 'Backfill movie and screen public IDs before applying this migration.', 1;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Screens",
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
                table: "Movies",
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

            migrationBuilder.AlterColumn<string>(
                name: "PublicId",
                table: "Screens",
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
                table: "Movies",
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
