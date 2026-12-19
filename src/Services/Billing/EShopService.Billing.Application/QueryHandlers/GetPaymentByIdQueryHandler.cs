using EShopService.Billing.Application.Ports;

namespace EShopService.Billing.Application.QueryHandlers;

internal sealed class GetPaymentByIdQueryHandler
{
    private readonly IBillingRecordStore _recordStore;

    public GetPaymentByIdQueryHandler(IBillingRecordStore recordStore) => _recordStore = recordStore;

    public async Task<PaymentDetailsResult?> HandleAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await _recordStore.GetPaymentByIdAsync(paymentId, cancellationToken);
        return payment is null
            ? null
            : new PaymentDetailsResult(
                payment.PaymentId,
                payment.BuyerId,
                payment.Amount,
                payment.Currency,
                payment.Status,
                payment.InvoiceId,
                payment.CreatedAtUtc);
    }
}

public sealed record PaymentDetailsResult(
    Guid PaymentId,
    Guid BuyerId,
    decimal Amount,
    string Currency,
    string Status,
    Guid? InvoiceId,
    DateTimeOffset CreatedAtUtc);

