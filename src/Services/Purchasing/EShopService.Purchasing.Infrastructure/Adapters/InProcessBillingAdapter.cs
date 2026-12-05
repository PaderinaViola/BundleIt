using EShopService.Purchasing.Application.Ports;

namespace EShopService.Purchasing.Infrastructure.Adapters;

internal sealed class InProcessBillingAdapter : IBillingServicePort
{
    private readonly ILogger<InProcessBillingAdapter> _logger;

    public InProcessBillingAdapter(ILogger<InProcessBillingAdapter> logger)
    {
        _logger = logger;
    }

    public Task<PaymentAuthorizationResult> AuthorizePaymentAsync(
        Guid buyerId, decimal amount, string currency, Guid[] purchaseIds, Guid idempotencyKey, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "AuthorizePayment (In-Process): BuyerId={BuyerId}, Amount={Amount} {Currency}, PurchaseCount={Count}, IdempotencyKey={IdempotencyKey}",
            buyerId, amount, currency, purchaseIds.Length, idempotencyKey);

        // Simulate successful authorization
        var result = new PaymentAuthorizationResult(
            PaymentId: Guid.NewGuid(),
            Authorized: true,
            Status: "authorized",
            ProviderReference: $"LOCAL-{Guid.NewGuid():N}",
            FailureReasonCode: null,
            ProcessedAtUtc: DateTimeOffset.UtcNow);

        return Task.FromResult(result);
    }

    public Task<PaymentDetailsResult?> GetPaymentByIdAsync(Guid paymentId, CancellationToken ct = default)
    {
        _logger.LogInformation("GetPaymentById (In-Process): PaymentId={PaymentId}", paymentId);

        // For in-process, we'd typically look this up from the monolith's database
        // For now, return a mock result
        var result = new PaymentDetailsResult(
            PaymentId: paymentId,
            BuyerId: Guid.NewGuid(),
            Amount: 99.99m,
            Currency: "EUR",
            Status: "authorized",
            InvoiceId: null,
            CreatedAtUtc: DateTimeOffset.UtcNow);

        return Task.FromResult(result as PaymentDetailsResult)!;
    }

    public Task<RefundResult> IssueRefundAsync(
        Guid paymentId, Guid purchaseId, decimal refundAmount, string currency, string reason, Guid idempotencyKey, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "IssueRefund (In-Process): PaymentId={PaymentId}, PurchaseId={PurchaseId}, Amount={Amount} {Currency}, Reason={Reason}, IdempotencyKey={IdempotencyKey}",
            paymentId, purchaseId, refundAmount, currency, reason, idempotencyKey);

        // Simulate successful refund
        var result = new RefundResult(
            RefundId: Guid.NewGuid(),
            PaymentId: paymentId,
            PurchaseId: purchaseId,
            Amount: refundAmount,
            Currency: currency,
            Status: "refunded",
            RefundedAtUtc: DateTimeOffset.UtcNow);

        return Task.FromResult(result);
    }
}
