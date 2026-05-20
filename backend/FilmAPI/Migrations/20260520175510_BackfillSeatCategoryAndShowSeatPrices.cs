using FilmAPI.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilmAPI.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(FilmDbContext))]
    [Migration("20260520175510_BackfillSeatCategoryAndShowSeatPrices")]
    public partial class BackfillSeatCategoryAndShowSeatPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                @"
UPDATE `SalaPosti`
SET `SeatCategory` = CASE
    WHEN `IsWheelchair` = TRUE THEN 3
    WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'ACCESS%' THEN 3
    WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'VIP%' THEN 2
    WHEN UPPER(TRIM(COALESCE(`Settore`, ''))) LIKE 'GALLERIA%' THEN 1
    ELSE 0
END
WHERE `SeatCategory` = 0;
");

            migrationBuilder.Sql(
                @"
INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
SELECT s.`Id`, 0,
    CASE
        WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN ROUND(s.`PrezzoBase` / 100.0, 2)
        ELSE s.`PrezzoBase`
    END
FROM `Shows` s
WHERE NOT EXISTS (
    SELECT 1
    FROM `ShowSeatPrices` sp
    WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 0
);
");

            migrationBuilder.Sql(
                @"
INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
SELECT s.`Id`, 1,
    CASE
        WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN ROUND(s.`PrezzoBase` / 100.0, 2)
        ELSE s.`PrezzoBase`
    END
FROM `Shows` s
WHERE NOT EXISTS (
    SELECT 1
    FROM `ShowSeatPrices` sp
    WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 1
);
");

            migrationBuilder.Sql(
                @"
INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
SELECT s.`Id`, 2,
    ROUND(
        (CASE
            WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN s.`PrezzoBase` / 100.0
            ELSE s.`PrezzoBase`
        END) * 1.20,
        2)
FROM `Shows` s
WHERE NOT EXISTS (
    SELECT 1
    FROM `ShowSeatPrices` sp
    WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 2
);
");

            migrationBuilder.Sql(
                @"
INSERT INTO `ShowSeatPrices` (`ShowId`, `SeatCategory`, `PrezzoBase`)
SELECT s.`Id`, 3,
    ROUND(
        (CASE
            WHEN s.`PrezzoBase` > 50 AND s.`PrezzoBase` <= 5000 THEN s.`PrezzoBase` / 100.0
            ELSE s.`PrezzoBase`
        END) * 0.80,
        2)
FROM `Shows` s
WHERE NOT EXISTS (
    SELECT 1
    FROM `ShowSeatPrices` sp
    WHERE sp.`ShowId` = s.`Id` AND sp.`SeatCategory` = 3
);
");

            migrationBuilder.Sql(
                @"
UPDATE `Biglietti` b
SET `SeatCategory` = COALESCE((
    SELECT sp.`SeatCategory`
    FROM `SalaPosti` sp
    WHERE sp.`Id` = b.`SalaPostoId`
    LIMIT 1
), b.`SeatCategory`)
WHERE b.`SeatCategory` = 0;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM `ShowSeatPrices`;");
            migrationBuilder.Sql("UPDATE `SalaPosti` SET `SeatCategory` = 0;");
            migrationBuilder.Sql("UPDATE `Biglietti` SET `SeatCategory` = 0;");
        }
    }
}
