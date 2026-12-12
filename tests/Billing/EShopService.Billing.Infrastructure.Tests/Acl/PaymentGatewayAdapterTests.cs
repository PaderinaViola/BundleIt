using System.Net;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Infrastructure.Acl;
using EShopService.Billing.Infrastructure.Acl.ExternalContracts;

namespace EShopService.Billing.Infrastructure.Tests.Acl;

public sealed class PaymentGatewayAdapterTests
{
    [Fact]
    public async Task CaptureAsync_MapsGatewayUnavailableStatusToDomainException()
    {
        var adapter = CreateAdapter((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        var exception = await Assert.ThrowsAsync<PaymentGatewayUnavailableException>(
            () => adapter.CaptureAsync(new GatewayChargeRequest_DTO()));

        Assert.Equal("payment_gateway_unavailable", exception.Code);
    }

    [Fact]
    public async Task CaptureAsync_MapsHttpRequestFailureToDomainException()
    {
        var adapter = CreateAdapter((_, _) => throw new HttpRequestException("Connection failed."));

        var exception = await Assert.ThrowsAsync<PaymentGatewayUnavailableException>(
            () => adapter.CaptureAsync(new GatewayChargeRequest_DTO()));

        Assert.Equal("payment_gateway_unavailable", exception.Code);
    }

    [Fact]
    public async Task CaptureAsync_MapsTimeoutToDomainException()
    {
        var adapter = CreateAdapter((_, _) => throw new TimeoutException("Request timed out."));

        var exception = await Assert.ThrowsAsync<PaymentGatewayUnavailableException>(
            () => adapter.CaptureAsync(new GatewayChargeRequest_DTO()));

        Assert.Equal("payment_gateway_unavailable", exception.Code);
    }

    [Fact]
    public async Task CaptureAsync_ExposesBusinessErrorForAclTranslation()
    {
        var adapter = CreateAdapter((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.PaymentRequired)
        {
            Content = new StringContent("{\"code\":\"card_declined\"}")
        }));

        var exception = await Assert.ThrowsAsync<GatewayBusinessException>(
            () => adapter.CaptureAsync(new GatewayChargeRequest_DTO()));

        Assert.Equal("card_declined", exception.Error.code);
    }

    private static PaymentGatewayAdapter CreateAdapter(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
    {
        var client = new HttpClient(new StubHttpMessageHandler(sendAsync))
        {
            BaseAddress = new Uri("https://gateway.test")
        };
        return new PaymentGatewayAdapter(client);
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => sendAsync(request, cancellationToken);
    }
}
