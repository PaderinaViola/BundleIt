using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Application.CommandHandlers;

internal sealed class IssueRefundCommandHandler
{
    private readonly IPaymentGatewayPort _paymentGateway;
    private readonly IBillingRecordStore _recordStore;

    public IssueRefundCommandHandler(IPaymentGatewayPort paymentGateway, IBillingRecordStore recordStore)
    {
        _paymentGateway = paymentGateway;
        _recordStore = recordStore;
    }

    public async Task<RefundResult> HandleAsync(
        Guid paymentId,
        Guid purchaseId,
        Money refundAmount,
        string reason,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refundAmount);

        var payment = await _recordStore.GetPaymentByIdForUpdateAsync(paymentId, cancellationToken);
        if (payment is null)
            throw new PaymentNotFoundException(paymentId);

        var receipt = await _paymentGateway.IssueRefundAsync(
            new PaymentId(paymentId),
            new PurchaseId(purchaseId),
            refundAmount,
            idempotencyKey,
            cancellationToken);

        await _recordStore.SavePaymentAsync(payment with { Status = "Refunded" }, cancellationToken);
        await _recordStore.SaveRefundAsync(new BillingRefundRecord(
            receipt.RefundId.Value,
            paymentId,
            purchaseId,
            receipt.RefundedAmount.Amount,
            receipt.RefundedAmount.Currency,
            "Refunded",
            receipt.RefundedAtUtc), cancellationToken);

        return new RefundResult(
            receipt.RefundId.Value,
            paymentId,
            purchaseId,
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

