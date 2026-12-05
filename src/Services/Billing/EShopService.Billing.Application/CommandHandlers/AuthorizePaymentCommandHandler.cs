using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Application.Ports;

namespace EShopService.Billing.Application.CommandHandlers;

public sealed class AuthorizePaymentCommandHandler
{
    private readonly IPaymentGatewayPort _paymentGateway;

    public AuthorizePaymentCommandHandler(IPaymentGatewayPort paymentGateway)
        => _paymentGateway = paymentGateway;

    public async Task<PaymentAuthorizationResult> HandleAsync(
        Guid buyerId,
        Money totalAmount,
        Guid[] purchaseIds,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(totalAmount);
        if (purchaseIds.Length == 0)
            throw new ArgumentException("At least one purchase is required.", nameof(purchaseIds));

        var purchaseId = new PurchaseId(purchaseIds[0]);

        try
        {
            var receipt = await _paymentGateway.CapturePaymentAsync(
                purchaseId,
                totalAmount,
                idempotencyKey,
                cancellationToken);

            return new PaymentAuthorizationResult(
                receipt.PaymentId.Value,
                true,
                "Captured",
                receipt.PaymentId.Value.ToString("D"),
                null,
                receipt.ProcessedAtUtc);
        }
        catch (DomainException ex)
        {
            return new PaymentAuthorizationResult(
                PaymentId.New().Value,
                false,
                "Declined",
                null,
                ex.Code,
                DateTimeOffset.UtcNow);
        }
    }
}

public sealed record PaymentAuthorizationResult(
    Guid PaymentId,
    bool Authorized,
    string Status,
    string? ProviderReference,
    string? FailureReasonCode,
    DateTimeOffset ProcessedAtUtc);

