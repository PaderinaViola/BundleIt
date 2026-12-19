namespace EShopService.Billing.Application.Ports;

public interface IBillingRecordStore
{
    Task<BillingPaymentRecord?> GetPaymentByPurchaseIdForUpdateAsync(
        Guid purchaseId,
        CancellationToken cancellationToken = default);

    Task<BillingPaymentRecord?> GetPaymentByIdForUpdateAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<BillingPaymentRecord?> GetPaymentByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task SavePaymentAsync(BillingPaymentRecord payment, CancellationToken cancellationToken = default);
    Task SaveRefundAsync(BillingRefundRecord refund, CancellationToken cancellationToken = default);
    Task SavePayoutAsync(BillingPayoutRecord payout, CancellationToken cancellationToken = default);
}
