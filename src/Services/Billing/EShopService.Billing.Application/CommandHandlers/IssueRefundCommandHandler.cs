using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Application.Ports;

namespace EShopService.Billing.Application.CommandHandlers;

public sealed class IssueRefundCommandHandler
{
    private readonly IPaymentGatewayPort _paymentGateway;

    public IssueRefundCommandHandler(IPaymentGatewayPort paymentGateway)
        => _paymentGateway = paymentGateway;

    public async Task<RefundResult> HandleAsync(
        Guid paymentId,
        Guid purchaseId,
        Money refundAmount,
        string reason,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refundAmount);

        var receipt = await _paymentGateway.IssueRefundAsync(
            new PaymentId(paymentId),
            new PurchaseId(purchaseId),
            refundAmount,
            idempotencyKey,
            cancellationToken);

        return new RefundResult(
            receipt.RefundId.Value,
            receipt.OriginalPaymentId.Value,
            receipt.OriginalPaymentId.Value,
            receipt.RefundedAmount.Amount,
            receipt.RefundedAmount.Currency,
            "Refunded",
            receipt.RefundedAtUtc);
    }
}

public sealed record RefundResult(
    Guid RefundId,
    Guid PaymentId,
    Guid PurchaseId,
    decimal Amount,
    string Currency,
    string Status,
    DateTimeOffset RefundedAtUtc);

