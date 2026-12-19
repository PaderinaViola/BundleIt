using System.Security.Cryptography;
using System.Text;
using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Infrastructure.Acl;

internal sealed class DeterministicPaymentGateway : IPaymentGatewayPort
{
    public Task<PaymentReceipt> CapturePaymentAsync(
        PurchaseId purchaseId,
        Money expectedAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paymentId = new PaymentId(CreateStableId($"payment:{purchaseId.Value:D}:{idempotencyKey:D}"));
        return Task.FromResult(new PaymentReceipt(paymentId, purchaseId, expectedAmount, DateTimeOffset.UtcNow));
    }

    public Task<RefundReceipt> IssueRefundAsync(
        PaymentId paymentId,
        PurchaseId purchaseId,
        Money refundAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var refundId = new RefundId(CreateStableId($"refund:{paymentId.Value:D}:{idempotencyKey:D}"));
        return Task.FromResult(new RefundReceipt(refundId, paymentId, refundAmount, DateTimeOffset.UtcNow));
    }

    public Task<PaymentReceipt?> FindPaymentByPurchaseAsync(
        PurchaseId purchaseId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<PaymentReceipt?>(null);
    }

    private static Guid CreateStableId(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return new Guid(hash[..16]);
    }
}
