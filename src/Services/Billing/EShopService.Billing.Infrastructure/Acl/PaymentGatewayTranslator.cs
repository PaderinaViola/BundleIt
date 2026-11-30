using System.Globalization;
using System.Security.Cryptography;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Infrastructure.Acl.ExternalContracts;

namespace EShopService.Billing.Infrastructure.Acl;

internal sealed class PaymentGatewayTranslator
{
    private static readonly IReadOnlyDictionary<string, int> MinorUnits =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["PLN"] = 2,
            ["EUR"] = 2,
            ["USD"] = 2,
            ["GBP"] = 2,
            ["CHF"] = 2,
            ["JPY"] = 0
        };

    public GatewayChargeRequestDto ToGatewayChargeRequest(PurchaseId purchaseId, Money amount, Guid idempotencyKey)
    {
        ArgumentNullException.ThrowIfNull(amount);
        var currency = NormalizeCurrency(amount.Currency);
        return new GatewayChargeRequestDto
        {
            amount = ToMinorUnits(amount.Amount, currency),
            currency = currency.ToLowerInvariant(),
            metadata = new Dictionary<string, string>
            {
                ["purchase_id"] = purchaseId.Value.ToString("D", CultureInfo.InvariantCulture)
            },
            idempotency_key = idempotencyKey.ToString("D", CultureInfo.InvariantCulture)
        };
    }

    public GatewayRefundRequestDto ToGatewayRefundRequest(PaymentId paymentId, Money amount, Guid idempotencyKey)
    {
        ArgumentNullException.ThrowIfNull(amount);
        var currency = NormalizeCurrency(amount.Currency);
        return new GatewayRefundRequestDto
        {
            amount = ToMinorUnits(amount.Amount, currency),
            currency = currency.ToLowerInvariant(),
            payment_id = paymentId.Value.ToString("D", CultureInfo.InvariantCulture),
            idempotency_key = idempotencyKey.ToString("D", CultureInfo.InvariantCulture)
        };
    }

    public PaymentReceipt ToDomainReceipt(GatewayChargeResponseDto response)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (string.IsNullOrWhiteSpace(response.id))
            throw new ArgumentException("The gateway payment id is required.", nameof(response));
        if (!string.Equals(response.status, "succeeded", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The gateway payment was not successful.", nameof(response));
        if (response.amount_received < 0)
            throw new ArgumentOutOfRangeException(nameof(response), "The gateway amount cannot be negative.");
        if (!response.metadata.TryGetValue("purchase_id", out var purchaseIdText) ||
            !Guid.TryParse(purchaseIdText, out var purchaseGuid))
            throw new ArgumentException("The gateway purchase_id metadata is invalid.", nameof(response));

        var currency = NormalizeCurrency(response.currency);
        return new PaymentReceipt(
            CreatePaymentId(response.id),
            new PurchaseId(purchaseGuid),
            Money.Of(FromMinorUnits(response.amount_received, currency), currency),
            response.processed_at == default ? DateTimeOffset.UtcNow : response.processed_at);
    }

    public RefundReceipt ToDomainRefundReceipt(GatewayRefundResponseDto response, PaymentId originalPaymentId)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (string.IsNullOrWhiteSpace(response.id))
            throw new ArgumentException("The gateway refund id is required.", nameof(response));
        if (response.amount < 0)
            throw new ArgumentOutOfRangeException(nameof(response), "The gateway amount cannot be negative.");

        var currency = NormalizeCurrency(response.currency);
        return new RefundReceipt(
            CreateRefundId(response.id),
            originalPaymentId,
            Money.Of(FromMinorUnits(response.amount, currency), currency),
            response.processed_at == default ? DateTimeOffset.UtcNow : response.processed_at);
    }

    public DomainException ToDomainException(GatewayErrorResponseDto error, PurchaseId purchaseId, Money expectedAmount)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(expectedAmount);

        return error.code switch
        {
            "amount_received_mismatch" => CreateAmountMismatchException(error, expectedAmount),
            "payment_intent_expired" or "charge_expired" => new PaymentDeadlineExceededException(purchaseId),
            "card_declined" or "insufficient_funds" => new PaymentDeclinedByProviderException(),
            _ => new PaymentGatewayUnavailableException()
        };
    }

    private static PaymentAmountMismatchException CreateAmountMismatchException(
        GatewayErrorResponseDto error,
        Money expectedAmount)
    {
        // If the error response contains the actual amount that was received, use it
        if (error.amount_received.HasValue && !string.IsNullOrWhiteSpace(error.currency))
        {
            var currency = NormalizeCurrency(error.currency);
            var actualAmount = Money.Of(FromMinorUnits(error.amount_received.Value, currency), currency);
            return new PaymentAmountMismatchException(expectedAmount, actualAmount);
        }

        // Otherwise, we can only report the expected amount
        return new PaymentAmountMismatchException(expectedAmount, expectedAmount);
    }

    private static string NormalizeCurrency(string currency)
    {
        var normalized = (currency ?? string.Empty).Trim().ToUpperInvariant();
        if (!MinorUnits.ContainsKey(normalized))
            throw new ArgumentException($"Unsupported currency '{currency}'.", nameof(currency));
        return normalized;
    }

    private static long ToMinorUnits(decimal amount, string currency)
    {
        var scale = MinorUnits[currency];
        var factor = scale == 0 ? 1m : decimal.Parse($"1{new string('0', scale)}", NumberStyles.Integer, CultureInfo.InvariantCulture);
        var invariantAmount = decimal.Parse(amount.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return checked((long)decimal.Round(invariantAmount * factor, 0, MidpointRounding.ToEven));
    }

    private static decimal FromMinorUnits(long amount, string currency) =>
        amount / (decimal)Math.Pow(10, MinorUnits[currency]);

    private static PaymentId CreatePaymentId(string gatewayId)
    {
        var hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(gatewayId));
        return new PaymentId(new Guid(hash[..16]));
    }

    private static RefundId CreateRefundId(string gatewayId)
    {
        var hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(gatewayId));
        return new RefundId(new Guid(hash[..16]));
    }
}
