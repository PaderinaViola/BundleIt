using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Application.CommandHandlers;

public sealed class RequestPayoutCommandHandler
{
    public async Task<PayoutResult> HandleAsync(
        Guid artistId,
        Money requestedAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestedAmount);

        // TODO: Implement payout logic once Payout aggregate is added to domain
        await Task.CompletedTask;

        return new PayoutResult(
            Guid.NewGuid(),
            artistId,
            requestedAmount.Amount,
            requestedAmount.Currency,
            "Processing",
            DateTimeOffset.UtcNow);
    }
}

public sealed record PayoutResult(
    Guid PayoutId,
    Guid ArtistId,
    decimal Amount,
    string Currency,
    string Status,
    DateTimeOffset RequestedAtUtc);

