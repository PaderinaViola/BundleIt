using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Application.CommandHandlers;

internal sealed class RequestPayoutCommandHandler
{
    private readonly IBillingRecordStore _recordStore;

    public RequestPayoutCommandHandler(IBillingRecordStore recordStore) => _recordStore = recordStore;

    public async Task<PayoutResult> HandleAsync(
        Guid artistId,
        Money requestedAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestedAmount);

        var result = new PayoutResult(
            idempotencyKey,
            artistId,
            requestedAmount.Amount,
            requestedAmount.Currency,
            "Processing",
            DateTimeOffset.UtcNow);

        await _recordStore.SavePayoutAsync(new BillingPayoutRecord(
            result.PayoutId,
            result.ArtistId,
            result.Amount,
            result.Currency,
            result.Status,
            result.RequestedAtUtc), cancellationToken);

        return result;
    }
}

public sealed record PayoutResult(
    Guid PayoutId,
    Guid ArtistId,
    decimal Amount,
    string Currency,
    string Status,
    DateTimeOffset RequestedAtUtc);

