namespace EShopService.Billing.Infrastructure.Persistence.Entities;

internal sealed class PaymentRecordEntity
{
    public Guid PaymentId { get; set; }
    public Guid BuyerId { get; set; }
    public Guid PurchaseId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid? InvoiceId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? ProviderReference { get; set; }
    public string? FailureReasonCode { get; set; }
}
