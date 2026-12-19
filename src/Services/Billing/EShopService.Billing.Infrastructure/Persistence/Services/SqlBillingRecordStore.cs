using EShopService.Billing.Application.Ports;
using EShopService.Billing.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace EShopService.Billing.Infrastructure.Persistence.Services;

internal sealed class SqlBillingRecordStore : IBillingRecordStore
{
    private readonly BillingDbContext _dbContext;

    public SqlBillingRecordStore(BillingDbContext dbContext) => _dbContext = dbContext;

    public async Task<BillingPaymentRecord?> GetPaymentByPurchaseIdForUpdateAsync(
        Guid purchaseId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Payments
            .OrderByDescending(payment => payment.CreatedAtUtc)
            .FirstOrDefaultAsync(payment => payment.PurchaseId == purchaseId, cancellationToken);
        return entity is null ? null : ToRecord(entity);
    }

    public async Task<BillingPaymentRecord?> GetPaymentByIdForUpdateAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Payments
            .SingleOrDefaultAsync(payment => payment.PaymentId == paymentId, cancellationToken);
        return entity is null ? null : ToRecord(entity);
    }

    public async Task<BillingPaymentRecord?> GetPaymentByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Payments
            .AsNoTracking()
            .SingleOrDefaultAsync(payment => payment.PaymentId == paymentId, cancellationToken);
        return entity is null ? null : ToRecord(entity);
    }

    public async Task SavePaymentAsync(BillingPaymentRecord payment, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Payments
            .SingleOrDefaultAsync(record => record.PaymentId == payment.PaymentId, cancellationToken);
        if (entity is null)
        {
            entity = await _dbContext.Payments
                .OrderByDescending(record => record.CreatedAtUtc)
                .FirstOrDefaultAsync(record => record.PurchaseId == payment.PurchaseId, cancellationToken);
        }

        if (entity is null)
        {
            entity = new PaymentRecordEntity { PaymentId = payment.PaymentId };
            _dbContext.Payments.Add(entity);
        }

        entity.BuyerId = payment.BuyerId;
        entity.PurchaseId = payment.PurchaseId;
        entity.Amount = payment.Amount;
        entity.Currency = payment.Currency;
        entity.Status = payment.Status;
        entity.InvoiceId = payment.InvoiceId;
        entity.CreatedAtUtc = payment.CreatedAtUtc;
        entity.ProviderReference = payment.ProviderReference;
        entity.FailureReasonCode = payment.FailureReasonCode;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveRefundAsync(BillingRefundRecord refund, CancellationToken cancellationToken = default)
    {
        _dbContext.Refunds.Add(new RefundRecordEntity
        {
            RefundId = refund.RefundId,
            PaymentId = refund.PaymentId,
            PurchaseId = refund.PurchaseId,
            Amount = refund.Amount,
            Currency = refund.Currency,
            Status = refund.Status,
            RefundedAtUtc = refund.RefundedAtUtc
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SavePayoutAsync(BillingPayoutRecord payout, CancellationToken cancellationToken = default)
    {
        _dbContext.Payouts.Add(new PayoutRecordEntity
        {
            PayoutId = payout.PayoutId,
            ArtistId = payout.ArtistId,
            Amount = payout.Amount,
            Currency = payout.Currency,
            Status = payout.Status,
            RequestedAtUtc = payout.RequestedAtUtc
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static BillingPaymentRecord ToRecord(PaymentRecordEntity entity) => new(
        entity.PaymentId,
        entity.BuyerId,
        entity.PurchaseId,
        entity.Amount,
        entity.Currency,
        entity.Status,
        entity.InvoiceId,
        entity.CreatedAtUtc,
        entity.ProviderReference,
        entity.FailureReasonCode);
}
