using EShopService.Billing.Application.CommandHandlers;
using EShopService.Billing.Application.QueryHandlers;
using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Application;

internal sealed class BillingService : IBillingService
{
    private readonly AuthorizePaymentCommandHandler _authorizePayment;
    private readonly GetPaymentByIdQueryHandler _getPaymentById;
    private readonly IssueRefundCommandHandler _issuePaymentRefund;
    private readonly RequestPayoutCommandHandler _requestArtistPayout;

    public BillingService(
        AuthorizePaymentCommandHandler authorizePayment,
        GetPaymentByIdQueryHandler getPaymentById,
        IssueRefundCommandHandler issuePaymentRefund,
        RequestPayoutCommandHandler requestArtistPayout)
    {
        _authorizePayment = authorizePayment;
        _getPaymentById = getPaymentById;
        _issuePaymentRefund = issuePaymentRefund;
        _requestArtistPayout = requestArtistPayout;
    }

    public Task<PaymentAuthorizationResult> AuthorizePaymentAsync(
        Guid buyerId,
        Money amount,
        Guid[] purchaseIds,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default) =>
        _authorizePayment.HandleAsync(buyerId, amount, purchaseIds, idempotencyKey, cancellationToken);

    public Task<PaymentDetailsResult?> GetPaymentByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default) =>
        _getPaymentById.HandleAsync(paymentId, cancellationToken);

    public Task<RefundResult> IssuePaymentRefundAsync(
        Guid paymentId,
        Guid purchaseId,
        Money amount,
        string reason,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default) =>
        _issuePaymentRefund.HandleAsync(paymentId, purchaseId, amount, reason, idempotencyKey, cancellationToken);

    public Task<PayoutResult> RequestArtistPayoutAsync(
        Guid artistId,
        Money amount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default) =>
        _requestArtistPayout.HandleAsync(artistId, amount, idempotencyKey, cancellationToken);
}
