using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilmAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddSeatCategoryAndShowSeatPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PrezzoBaseSnapshot",
                table: "ShowPostiStato",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrezzoTotaleSnapshot",
                table: "ShowPostiStato",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SeatCategorySnapshot",
                table: "ShowPostiStato",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SupplementoSalaSnapshot",
                table: "ShowPostiStato",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SeatCategory",
                table: "SalaPosti",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SeatCategory",
                table: "Biglietti",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ShowSeatPrices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ShowId = table.Column<int>(type: "int", nullable: false),
                    SeatCategory = table.Column<int>(type: "int", nullable: false),
                    PrezzoBase = table.Column<decimal>(type: "decimal(10,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShowSeatPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ShowSeatPrices_Shows_ShowId",
                        column: x => x.ShowId,
                        principalTable: "Shows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ShowSeatPrices_ShowId_SeatCategory",
                table: "ShowSeatPrices",
                columns: new[] { "ShowId", "SeatCategory" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ShowSeatPrices");

            migrationBuilder.DropColumn(
                name: "PrezzoBaseSnapshot",
                table: "ShowPostiStato");

            migrationBuilder.DropColumn(
                name: "PrezzoTotaleSnapshot",
                table: "ShowPostiStato");

            migrationBuilder.DropColumn(
                name: "SeatCategorySnapshot",
                table: "ShowPostiStato");

            migrationBuilder.DropColumn(
                name: "SupplementoSalaSnapshot",
                table: "ShowPostiStato");

            migrationBuilder.DropColumn(
                name: "SeatCategory",
                table: "SalaPosti");

            migrationBuilder.DropColumn(
                name: "SeatCategory",
                table: "Biglietti");
        }
    }
}
