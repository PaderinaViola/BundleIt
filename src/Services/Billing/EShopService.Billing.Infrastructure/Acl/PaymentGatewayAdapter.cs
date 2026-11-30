using System.Net.Http.Json;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Infrastructure.Acl.ExternalContracts;

namespace EShopService.Billing.Infrastructure.Acl;

internal sealed class PaymentGatewayAdapter
{
    private readonly HttpClient _httpClient;

    public PaymentGatewayAdapter(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<GatewayChargeResponseDto> CaptureAsync(
        GatewayChargeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/v1/payment_intents", request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<GatewayChargeResponseDto>(cancellationToken)
                ?? throw new InvalidOperationException("The payment gateway returned an empty charge response.");
        }
        catch (TimeoutException)
        {
            throw new PaymentGatewayUnavailableException();
        }
        catch (HttpRequestException)
        {
            throw new PaymentGatewayUnavailableException();
        }
    }

    public async Task<GatewayRefundResponseDto> RefundAsync(
        GatewayRefundRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/v1/refunds", request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<GatewayRefundResponseDto>(cancellationToken)
                ?? throw new InvalidOperationException("The payment gateway returned an empty refund response.");
        }
        catch (TimeoutException)
        {
            throw new PaymentGatewayUnavailableException();
        }
        catch (HttpRequestException)
        {
            throw new PaymentGatewayUnavailableException();
        }
    }

    public async Task<GatewayChargeResponseDto?> FindPaymentAsync(
        PaymentId paymentId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync(
                $"/v1/payment_intents/{paymentId.Value}", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<GatewayChargeResponseDto>(cancellationToken);
        }
        catch (TimeoutException)
        {
            throw new PaymentGatewayUnavailableException();
        }
        catch (HttpRequestException)
        {
            throw new PaymentGatewayUnavailableException();
        }
    }
}
