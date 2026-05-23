using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilmAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddFilmStatusAndTmdbId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Stato",
                table: "Films",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "TmdbId",
                table: "Films",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Films_TmdbId",
                table: "Films",
                column: "TmdbId",
                unique: true,
                filter: "[TmdbId] IS NOT NULL");

            migrationBuilder.Sql(@"
                UPDATE Films
                SET Stato = 0
                WHERE DataRilascio IS NOT NULL
                  AND DataRilascio > CURDATE()
                  AND Id NOT IN (SELECT DISTINCT FilmId FROM Shows WHERE State != 1);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Films_TmdbId",
                table: "Films");

            migrationBuilder.DropColumn(
                name: "Stato",
                table: "Films");

            migrationBuilder.DropColumn(
                name: "TmdbId",
                table: "Films");
        }
    }
}
