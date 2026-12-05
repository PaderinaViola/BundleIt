namespace EShopService.Purchasing.Application.Ports;

public interface IBillingServicePort
{
    /// <summary>
    /// Authorize a payment for a purchase. Amount is specified as decimal (major units) and currency code.
    /// </summary>
    Task<PaymentAuthorizationResult> AuthorizePaymentAsync(
        Guid buyerId, decimal amount, string currency, Guid[] purchaseIds, Guid idempotencyKey, CancellationToken ct = default);

    Task<PaymentDetailsResult?> GetPaymentByIdAsync(Guid paymentId, CancellationToken ct = default);

    /// <summary>
    /// Issue a refund. Amount is specified as decimal (major units) and currency code.
    /// </summary>
    Task<RefundResult> IssueRefundAsync(
        Guid paymentId, Guid purchaseId, decimal refundAmount, string currency, string reason, Guid idempotencyKey, CancellationToken ct = default);
}

public sealed record PaymentAuthorizationResult(
    Guid PaymentId,
    bool Authorized,
    string Status,
    string? ProviderReference,
    string? FailureReasonCode,
    DateTimeOffset ProcessedAtUtc);

public sealed record PaymentDetailsResult(
    Guid PaymentId,
    Guid BuyerId,
    decimal Amount,
    string Currency,
    string Status,
    string? InvoiceId,
    DateTimeOffset CreatedAtUtc);

public sealed record RefundResult(
    Guid RefundId,
    Guid PaymentId,
    Guid PurchaseId,
    decimal Amount,
    string Currency,
    string Status,
    DateTimeOffset RefundedAtUtc);

