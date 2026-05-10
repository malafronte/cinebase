using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilmAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddShowCancellationAndRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancellationPublicMessage",
                table: "Shows",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "Shows",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAtUtc",
                table: "Shows",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CancelledByUserId",
                table: "Shows",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "State",
                table: "Shows",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "Biglietti",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAtUtc",
                table: "Biglietti",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CancelledByUserId",
                table: "Biglietti",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrdineRefundId",
                table: "Biglietti",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ShowCancellations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ShowId = table.Column<int>(type: "int", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CancelledByUserId = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PublicMessage = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    InternalNotes = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RefundMode = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EmailRequested = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    EmailSubject = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EmailBody = table.Column<string>(type: "varchar(4000)", maxLength: 4000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShowCancellations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ShowCancellations_Shows_ShowId",
                        column: x => x.ShowId,
                        principalTable: "Shows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ShowCancellations_Users_CancelledByUserId",
                        column: x => x.CancelledByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ManualRefundReviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ShowCancellationId = table.Column<int>(type: "int", nullable: false),
                    OrdineId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    ReasonCode = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Resolution = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ResolutionNotes = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                    ReviewedByOperatorId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManualRefundReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManualRefundReviews_Ordini_OrdineId",
                        column: x => x.OrdineId,
                        principalTable: "Ordini",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualRefundReviews_ShowCancellations_ShowCancellationId",
                        column: x => x.ShowCancellationId,
                        principalTable: "ShowCancellations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualRefundReviews_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualRefundReviews_Users_ReviewedByOperatorId",
                        column: x => x.ReviewedByOperatorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ManualRefundReviews_Users_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ManualRefundReviews_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrdineRefunds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ShowCancellationId = table.Column<int>(type: "int", nullable: false),
                    OrdineId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Metodo = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ImportoCarta = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    ImportoCredito = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    ImportoTotale = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    StripePaymentIntentId = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StripeRefundId = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StripeRefundStatus = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreditRefundMovementId = table.Column<int>(type: "int", nullable: true),
                    FailureMessage = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    LastAttemptAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    EmailSentAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EmailLastError = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EmailRetryCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdineRefunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrdineRefunds_MovimentiCredito_CreditRefundMovementId",
                        column: x => x.CreditRefundMovementId,
                        principalTable: "MovimentiCredito",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OrdineRefunds_Ordini_OrdineId",
                        column: x => x.OrdineId,
                        principalTable: "Ordini",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdineRefunds_ShowCancellations_ShowCancellationId",
                        column: x => x.ShowCancellationId,
                        principalTable: "ShowCancellations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdineRefunds_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdineRefunds_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Shows_CancelledByUserId",
                table: "Shows",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Biglietti_CancelledByUserId",
                table: "Biglietti",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Biglietti_OrdineRefundId",
                table: "Biglietti",
                column: "OrdineRefundId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_CreatedByUserId",
                table: "ManualRefundReviews",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_OrdineId",
                table: "ManualRefundReviews",
                column: "OrdineId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_ReasonCode_CreatedAtUtc",
                table: "ManualRefundReviews",
                columns: new[] { "ReasonCode", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_ReviewedByOperatorId",
                table: "ManualRefundReviews",
                column: "ReviewedByOperatorId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_ReviewedByUserId",
                table: "ManualRefundReviews",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_ShowCancellationId_OrdineId",
                table: "ManualRefundReviews",
                columns: new[] { "ShowCancellationId", "OrdineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_Status_CreatedAtUtc",
                table: "ManualRefundReviews",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManualRefundReviews_UserId",
                table: "ManualRefundReviews",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdineRefunds_CreatedByUserId",
                table: "OrdineRefunds",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdineRefunds_CreditRefundMovementId",
                table: "OrdineRefunds",
                column: "CreditRefundMovementId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdineRefunds_OrdineId",
                table: "OrdineRefunds",
                column: "OrdineId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrdineRefunds_ShowCancellationId_Status",
                table: "OrdineRefunds",
                columns: new[] { "ShowCancellationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OrdineRefunds_StripeRefundId",
                table: "OrdineRefunds",
                column: "StripeRefundId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdineRefunds_UserId_CreatedAtUtc",
                table: "OrdineRefunds",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ShowCancellations_CancelledAtUtc",
                table: "ShowCancellations",
                column: "CancelledAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ShowCancellations_CancelledByUserId",
                table: "ShowCancellations",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ShowCancellations_ShowId",
                table: "ShowCancellations",
                column: "ShowId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Biglietti_OrdineRefunds_OrdineRefundId",
                table: "Biglietti",
                column: "OrdineRefundId",
                principalTable: "OrdineRefunds",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Biglietti_Users_CancelledByUserId",
                table: "Biglietti",
                column: "CancelledByUserId",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Shows_Users_CancelledByUserId",
                table: "Shows",
                column: "CancelledByUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Biglietti_OrdineRefunds_OrdineRefundId",
                table: "Biglietti");

            migrationBuilder.DropForeignKey(
                name: "FK_Biglietti_Users_CancelledByUserId",
                table: "Biglietti");

            migrationBuilder.DropForeignKey(
                name: "FK_Shows_Users_CancelledByUserId",
                table: "Shows");

            migrationBuilder.DropTable(
                name: "ManualRefundReviews");

            migrationBuilder.DropTable(
                name: "OrdineRefunds");

            migrationBuilder.DropTable(
                name: "ShowCancellations");

            migrationBuilder.DropIndex(
                name: "IX_Shows_CancelledByUserId",
                table: "Shows");

            migrationBuilder.DropIndex(
                name: "IX_Biglietti_CancelledByUserId",
                table: "Biglietti");

            migrationBuilder.DropIndex(
                name: "IX_Biglietti_OrdineRefundId",
                table: "Biglietti");

            migrationBuilder.DropColumn(
                name: "CancellationPublicMessage",
                table: "Shows");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "Shows");

            migrationBuilder.DropColumn(
                name: "CancelledAtUtc",
                table: "Shows");

            migrationBuilder.DropColumn(
                name: "CancelledByUserId",
                table: "Shows");

            migrationBuilder.DropColumn(
                name: "State",
                table: "Shows");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "Biglietti");

            migrationBuilder.DropColumn(
                name: "CancelledAtUtc",
                table: "Biglietti");

            migrationBuilder.DropColumn(
                name: "CancelledByUserId",
                table: "Biglietti");

            migrationBuilder.DropColumn(
                name: "OrdineRefundId",
                table: "Biglietti");
        }
    }
}
