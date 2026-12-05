using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Application.QueryHandlers;

public sealed class GetPaymentByIdQueryHandler
{
    public async Task<PaymentDetailsResult?> HandleAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        // TODO: Implement once Payment aggregate is added to domain
        await Task.CompletedTask;
        return null;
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

