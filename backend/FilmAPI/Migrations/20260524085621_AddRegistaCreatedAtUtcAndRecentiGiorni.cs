using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilmAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddRegistaCreatedAtUtcAndRecentiGiorni : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "Registi",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "RegistiRecentiGiorni",
                table: "PlatformSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            var cutoff = DateTime.UtcNow.AddDays(-90).ToString("yyyy-MM-dd HH:mm:ss");
            migrationBuilder.Sql(
                $"UPDATE Registi SET CreatedAtUtc = '{cutoff}' WHERE CreatedAtUtc < '2020-01-01'");

            migrationBuilder.Sql(
                "UPDATE PlatformSettings SET RegistiRecentiGiorni = 30 WHERE RegistiRecentiGiorni = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "Registi");

            migrationBuilder.DropColumn(
                name: "RegistiRecentiGiorni",
                table: "PlatformSettings");
        }
    }
}
