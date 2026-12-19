using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Application.CommandHandlers;

internal sealed class AuthorizePaymentCommandHandler
{
    private readonly IPaymentGatewayPort _paymentGateway;
    private readonly IBillingRecordStore _recordStore;

    public AuthorizePaymentCommandHandler(IPaymentGatewayPort paymentGateway, IBillingRecordStore recordStore)
    {
        _paymentGateway = paymentGateway;
        _recordStore = recordStore;
    }

    public async Task<PaymentAuthorizationResult> HandleAsync(
        Guid buyerId,
        Money totalAmount,
        Guid[] purchaseIds,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(totalAmount);
        ArgumentNullException.ThrowIfNull(purchaseIds);
        if (purchaseIds.Length == 0)
            throw new ArgumentException("At least one purchase is required.", nameof(purchaseIds));

        var purchaseId = new PurchaseId(purchaseIds[0]);
        var existingPayment = await _recordStore.GetPaymentByPurchaseIdForUpdateAsync(purchaseId.Value, cancellationToken);
        if (existingPayment is not null && existingPayment.Status is "Captured" or "Refunded")
        {
            return new PaymentAuthorizationResult(
                existingPayment.PaymentId,
                true,
                existingPayment.Status,
                existingPayment.ProviderReference,
                existingPayment.FailureReasonCode,
                existingPayment.CreatedAtUtc);
        }

        PaymentAuthorizationResult result;
        try
        {
            var receipt = await _paymentGateway.CapturePaymentAsync(
                purchaseId,
                totalAmount,
                idempotencyKey,
                cancellationToken);

            result = new PaymentAuthorizationResult(
                existingPayment?.PaymentId ?? receipt.PaymentId.Value,
                true,
                "Captured",
                receipt.PaymentId.Value.ToString("D"),
                null,
                receipt.ProcessedAtUtc);
        }
        catch (PaymentDeclinedByProviderException exception)
        {
            result = new PaymentAuthorizationResult(
                idempotencyKey,
                false,
                "Declined",
                null,
                exception.Code,
                DateTimeOffset.UtcNow);
        }

        await _recordStore.SavePaymentAsync(new BillingPaymentRecord(
            result.PaymentId,
            buyerId,
            purchaseId.Value,
            totalAmount.Amount,
            totalAmount.Currency,
            result.Status,
            InvoiceId: null,
            result.ProcessedAtUtc,
            result.ProviderReference,
            result.FailureReasonCode), cancellationToken);

        return result;
    }
}

public sealed record PaymentAuthorizationResult(
    Guid PaymentId,
    bool Authorized,
    string Status,
    string? ProviderReference,
    string? FailureReasonCode,
    DateTimeOffset ProcessedAtUtc);

