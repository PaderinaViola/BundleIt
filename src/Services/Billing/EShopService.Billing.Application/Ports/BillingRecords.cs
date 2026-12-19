namespace EShopService.Billing.Application.Ports;

public sealed record BillingPaymentRecord(
    Guid PaymentId,
    Guid BuyerId,
    Guid PurchaseId,
    decimal Amount,
    string Currency,
    string Status,
    Guid? InvoiceId,
    DateTimeOffset CreatedAtUtc,
    string? ProviderReference,
    string? FailureReasonCode);

public sealed record BillingRefundRecord(
    Guid RefundId,
    Guid PaymentId,
    Guid PurchaseId,
    decimal Amount,
    string Currency,
    string Status,
    DateTimeOffset RefundedAtUtc);

public sealed record BillingPayoutRecord(
    Guid PayoutId,
    Guid ArtistId,
    decimal Amount,
    string Currency,
    string Status,
    DateTimeOffset RequestedAtUtc);
