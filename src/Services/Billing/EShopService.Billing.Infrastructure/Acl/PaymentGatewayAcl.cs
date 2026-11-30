using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Infrastructure.Acl;

internal sealed class PaymentGatewayAcl : IPaymentGatewayPort
{
    private readonly PaymentGatewayTranslator _translator;
    private readonly PaymentGatewayAdapter _adapter;

    public PaymentGatewayAcl(PaymentGatewayTranslator translator, PaymentGatewayAdapter adapter)
    {
        _translator = translator;
        _adapter = adapter;
    }

    public async Task<PaymentReceipt> CapturePaymentAsync(
        PurchaseId purchaseId,
        Money expectedAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var request = _translator.ToGatewayChargeRequest(purchaseId, expectedAmount, idempotencyKey);
        var response = await _adapter.CaptureAsync(request, cancellationToken);
        return _translator.ToDomainReceipt(response);
    }

    public async Task<RefundReceipt> IssueRefundAsync(
        PaymentId paymentId,
        PurchaseId purchaseId,
        Money refundAmount,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var request = _translator.ToGatewayRefundRequest(paymentId, refundAmount, idempotencyKey);
        var response = await _adapter.RefundAsync(request, cancellationToken);
        return _translator.ToDomainRefundReceipt(response, paymentId);
    }

    public async Task<PaymentReceipt?> FindPaymentByPurchaseAsync(
        PurchaseId purchaseId,
        CancellationToken cancellationToken = default)
    {
        var response = await _adapter.FindPaymentAsync(new PaymentId(purchaseId.Value), cancellationToken);
        return response is null ? null : _translator.ToDomainReceipt(response);
    }
}
