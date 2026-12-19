namespace EShopService.Billing.Infrastructure.Persistence.Entities;

internal sealed class RefundRecordEntity
{
    public Guid RefundId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid PurchaseId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset RefundedAtUtc { get; set; }
}
