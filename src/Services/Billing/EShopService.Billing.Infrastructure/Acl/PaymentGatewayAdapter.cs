using System.Net;
using System.Net.Http.Json;
using System.Globalization;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Infrastructure.Acl.ExternalContracts;

namespace EShopService.Billing.Infrastructure.Acl;

internal sealed class PaymentGatewayAdapter
{
    private readonly HttpClient _httpClient;

    public PaymentGatewayAdapter(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<GatewayChargeResponse_DTO> CaptureAsync(
        GatewayChargeRequest_DTO request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/v1/payment_intents", request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.BadGateway or
                HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout)
                throw new PaymentGatewayUnavailableException();

            if (response.StatusCode is HttpStatusCode.PaymentRequired or HttpStatusCode.UnprocessableEntity)
            {
                var error = await response.Content.ReadFromJsonAsync<GatewayError_DTO>(cancellationToken)
                    ?? throw new InvalidOperationException("The payment gateway returned an empty error response.");
                throw new GatewayBusinessException(error);
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<GatewayChargeResponse_DTO>(cancellationToken)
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

    public async Task<GatewayRefundResponse_DTO> RefundAsync(
        GatewayRefundRequest_DTO request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/v1/refunds", request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.BadGateway or
                HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout)
                throw new PaymentGatewayUnavailableException();

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<GatewayRefundResponse_DTO>(cancellationToken)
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

    public async Task<GatewayChargeResponse_DTO?> FindPaymentAsync(
        PurchaseId purchaseId,
        CancellationToken cancellationToken = default)
    {
        var purchaseIdText = purchaseId.Value.ToString("D", CultureInfo.InvariantCulture);
        var query = Uri.EscapeDataString("metadata[purchase_id]") + "=" +
                    Uri.EscapeDataString(purchaseIdText);
        try
        {
            using var response = await _httpClient.GetAsync(
                $"/v1/payment_intents?{query}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (response.StatusCode is HttpStatusCode.BadGateway or
                HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout)
                throw new PaymentGatewayUnavailableException();

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<GatewayChargeResponse_DTO>(cancellationToken);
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
