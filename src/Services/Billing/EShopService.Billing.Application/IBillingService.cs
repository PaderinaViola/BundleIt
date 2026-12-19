using EShopService.Billing.Application.CommandHandlers;
using EShopService.Billing.Application.QueryHandlers;
using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Application;

public interface IBillingService
{
    Task<PaymentAuthorizationResult> AuthorizePaymentAsync(
        Guid buyerId,
        Money amount,
        Guid[] purchaseIds,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<PaymentDetailsResult?> GetPaymentByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<RefundResult> IssuePaymentRefundAsync(
        Guid paymentId,
        Guid purchaseId,
        Money amount,
        string reason,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<PayoutResult> RequestArtistPayoutAsync(
        Guid artistId,
        Money amount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default);
}
