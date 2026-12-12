using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Infrastructure.Acl;
using EShopService.Billing.Infrastructure.Acl.ExternalContracts;

namespace EShopService.Billing.Infrastructure.Tests.Acl;

public sealed class PaymentGatewayTranslatorTests
{
    private readonly PaymentGatewayTranslator _translator = new();
    private readonly PurchaseId _purchaseId = new(Guid.Parse("9d8bd5a3-4f71-4ff7-9c4a-9df5d91e11f3"));
    private readonly PaymentId _paymentId = new(Guid.Parse("1a3b6d84-3b22-4ec1-9ae3-e6d01234abcd"));
    private readonly Money _amount = Money.Of(80.35m, "EUR");
    private readonly Guid _idempotencyKey = Guid.Parse("d53a4c68-4314-49d5-9075-ea961bf5644a");

    [Fact]
    public void ToGatewayChargeRequest_MapsMoneyAndIdentifiersUsingInvariantFormatting()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var result = _translator.ToGatewayChargeRequest(_purchaseId, _amount, _idempotencyKey);

            Assert.Equal(8035L, result.amount);
            Assert.Equal("eur", result.currency);
            Assert.Equal(_purchaseId.Value.ToString("D", CultureInfo.InvariantCulture), result.metadata["purchase_id"]);
            Assert.Equal(_idempotencyKey.ToString("D", CultureInfo.InvariantCulture), result.idempotency_key);
            Assert.Equal("80.35", _amount.Amount.ToString("0.00", CultureInfo.InvariantCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void ToGatewayRefundRequest_MapsAllForeignRequestFields()
    {
        var refundAmount = Money.Of(12.50m, "EUR");

        var result = _translator.ToGatewayRefundRequest(_paymentId, refundAmount, _idempotencyKey);

        Assert.Equal(1250L, result.amount);
        Assert.Equal("eur", result.currency);
        Assert.Equal(_paymentId.Value.ToString("D", CultureInfo.InvariantCulture), result.payment_id);
        Assert.Equal(_idempotencyKey.ToString("D", CultureInfo.InvariantCulture), result.idempotency_key);
    }

    [Fact]
    public void ToDomainReceipt_MapsGatewayFieldsToDomainValuesAndPreservesIsoTimestamp()
    {
        var processedAt = DateTimeOffset.Parse(
            "2026-12-12T13:30:45.1234567+00:00",
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
        var response = new GatewayChargeResponse_DTO
        {
            id = "gw_payment_123",
            status = "succeeded",
            amount_received = 8035,
            currency = "eur",
            metadata = new Dictionary<string, string>
            {
                ["purchase_id"] = _purchaseId.Value.ToString("D", CultureInfo.InvariantCulture)
            },
            processed_at = processedAt
        };

        var result = _translator.ToDomainReceipt(response);

        Assert.Equal(ExpectedPaymentId(response.id), result.PaymentId);
        Assert.Equal(_purchaseId, result.PurchaseId);
        Assert.Equal(Money.Of(80.35m, "EUR"), result.CapturedAmount);
        Assert.Equal(processedAt, result.ProcessedAtUtc);
    }

    [Fact]
    public void ToDomainRefundReceipt_MapsGatewayFieldsToDomainValues()
    {
        var processedAt = DateTimeOffset.Parse(
            "2026-12-12T13:30:45+00:00",
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
        var response = new GatewayRefundResponse_DTO
        {
            id = "gw_refund_456",
            amount = 1250,
            currency = "eur",
            processed_at = processedAt
        };

        var result = _translator.ToDomainRefundReceipt(response, _paymentId);

        Assert.Equal(ExpectedRefundId(response.id), result.RefundId);
        Assert.Equal(_paymentId, result.OriginalPaymentId);
        Assert.Equal(Money.Of(12.50m, "EUR"), result.RefundedAmount);
        Assert.Equal(processedAt, result.RefundedAtUtc);
    }

    [Theory]
    [InlineData("amount_received_mismatch")]
    [InlineData("payment_intent_expired")]
    [InlineData("charge_expired")]
    [InlineData("card_declined")]
    [InlineData("insufficient_funds")]
    [InlineData("unrecognized_provider_code")]
    public void ToDomainException_MapsEveryDocumentedBusinessCodeAndUnknownFallback(string providerCode)
    {
        var error = new GatewayError_DTO
        {
            code = providerCode,
            amount_received = 8000,
            currency = "eur"
        };

        var result = _translator.ToDomainException(error, _purchaseId, _amount);

        switch (providerCode)
        {
            case "amount_received_mismatch":
                var mismatch = Assert.IsType<PaymentAmountMismatchException>(result);
                Assert.Equal("payment_amount_mismatch", mismatch.Code);
                Assert.Equal(Money.Of(80.00m, "EUR"), mismatch.ActualAmount);
                break;
            case "payment_intent_expired":
            case "charge_expired":
                Assert.Equal("payment_deadline_exceeded", Assert.IsType<PaymentDeadlineExceededException>(result).Code);
                break;
            case "card_declined":
            case "insufficient_funds":
                Assert.Equal("payment_declined_by_provider", Assert.IsType<PaymentDeclinedByProviderException>(result).Code);
                break;
            default:
                Assert.Equal("payment_gateway_unavailable", Assert.IsType<PaymentGatewayUnavailableException>(result).Code);
                break;
        }
    }

    private static PaymentId ExpectedPaymentId(string gatewayId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(gatewayId));
        return new PaymentId(new Guid(hash[..16]));
    }

    private static RefundId ExpectedRefundId(string gatewayId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(gatewayId));
        return new RefundId(new Guid(hash[..16]));
    }
}
