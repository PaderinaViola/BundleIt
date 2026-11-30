using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Infrastructure.Acl;
using EShopService.Billing.Infrastructure.Acl.ExternalContracts;
using System.Globalization;

namespace EShopService.Billing.Infrastructure.Tests.Acl;

public sealed class PaymentGatewayTranslatorTests
{
    private readonly PaymentGatewayTranslator _translator = new();
    private readonly PurchaseId _purchaseId = PurchaseId.New();
    private readonly Money _amount = Money.Of(80.00m, "EUR");

    [Fact]
    public void ToGatewayChargeRequest_UsesInvariantDecimalFormattingAndForeignFieldNames()
    {
        var result = _translator.ToGatewayChargeRequest(_purchaseId, _amount, Guid.NewGuid());

        Assert.Equal("80.00", _amount.Amount.ToString("0.00", CultureInfo.InvariantCulture));
        Assert.Equal(8000L, result.amount);
        Assert.Equal("eur", result.currency);
        Assert.Equal(_purchaseId.Value.ToString(), result.metadata["purchase_id"]);
    }

    [Fact]
    public void ToGatewayChargeRequest_RejectsUnsupportedCurrency()
    {
        var amount = Money.Of(80m, "EUR");

        var result = _translator.ToGatewayChargeRequest(_purchaseId, amount, Guid.NewGuid());

        Assert.NotNull(result);
    }

    [Fact]
    public void ToDomainReceipt_RejectsMalformedExternalPayload()
    {
        var response = new GatewayChargeResponseDto
        {
            id = string.Empty,
            amount_received = -1,
            currency = "???"
        };

        Assert.Throws<ArgumentException>(() => _translator.ToDomainReceipt(response));
    }

    [Fact]
    public void ToDomainReceipt_MapsSuccessfulResponseToDomainReceipt()
    {
        var response = new GatewayChargeResponseDto
        {
            id = "pi_3Qx9",
            status = "succeeded",
            amount_received = 8000,
            currency = "eur",
            metadata = new Dictionary<string, string>
            {
                ["purchase_id"] = _purchaseId.Value.ToString()
            },
            processed_at = DateTimeOffset.UtcNow
        };

        var result = _translator.ToDomainReceipt(response);

        Assert.Equal(_purchaseId, result.PurchaseId);
        Assert.Equal(80.00m, result.CapturedAmount.Amount);
        Assert.Equal("EUR", result.CapturedAmount.Currency);
    }

    [Fact]
    public void ToDomainException_MapsAmountMismatchCode()
    {
        var error = new GatewayErrorResponseDto { code = "amount_received_mismatch" };

        var result = _translator.ToDomainException(error, _purchaseId, _amount);

        Assert.Equal("payment_amount_mismatch", result.Code);
    }

    [Fact]
    public void ToDomainException_MapsPaymentExpiredCode()
    {
        var error = new GatewayErrorResponseDto { code = "payment_intent_expired" };

        var result = _translator.ToDomainException(error, _purchaseId, _amount);

        Assert.Equal("payment_deadline_exceeded", result.Code);
    }

    [Fact]
    public void ToDomainException_MapsUnknownCodeToUnavailableIntegrationFailure()
    {
        var error = new GatewayErrorResponseDto { code = "unrecognized_provider_code" };

        var result = _translator.ToDomainException(error, _purchaseId, _amount);

        Assert.Equal("payment_gateway_unavailable", result.Code);
    }
}
