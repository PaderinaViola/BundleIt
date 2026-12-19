using EShopService.Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EShopService.Billing.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BillingDbContext))]
[Migration("20261218010000_AddBillingIdempotencyAndRecords")]
public sealed class AddBillingIdempotencyAndRecords : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IdempotentRequestRecords",
            schema: "billing",
            columns: table => new
            {
                IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestPath = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                RequestPayloadHash = table.Column<string>(type: "char(64)", nullable: false),
                ResponseStatusCode = table.Column<int>(type: "int", nullable: false),
                ResponseBodyJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table => table.PrimaryKey(
                "PK_IdempotentRequestRecords",
                record => new { record.IdempotencyKey, record.RequestPath }));

        migrationBuilder.CreateTable(
            name: "Payments",
            schema: "billing",
            columns: table => new
            {
                PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BuyerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProviderReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                FailureReasonCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_Payments", payment => payment.PaymentId));

        migrationBuilder.CreateTable(
            name: "Refunds",
            schema: "billing",
            columns: table => new
            {
                RefundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                RefundedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Refunds", refund => refund.RefundId));

        migrationBuilder.CreateTable(
            name: "Payouts",
            schema: "billing",
            columns: table => new
            {
                PayoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ArtistId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Payouts", payout => payout.PayoutId));

        migrationBuilder.CreateIndex(
            name: "IX_Payments_PurchaseId",
            schema: "billing",
            table: "Payments",
            column: "PurchaseId");
        migrationBuilder.CreateIndex(
            name: "IX_Refunds_PaymentId",
            schema: "billing",
            table: "Refunds",
            column: "PaymentId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "IdempotentRequestRecords", schema: "billing");
        migrationBuilder.DropTable(name: "Payments", schema: "billing");
        migrationBuilder.DropTable(name: "Refunds", schema: "billing");
        migrationBuilder.DropTable(name: "Payouts", schema: "billing");
    }
}
