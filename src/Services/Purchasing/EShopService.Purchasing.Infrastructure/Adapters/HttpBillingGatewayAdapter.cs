using System.Net;
using System.Text.Json;
using EShopService.Purchasing.Application.Ports;
using EShopService.Purchasing.Domain.Exceptions;
using Polly;
using Polly.CircuitBreaker;
using Polly.Bulkhead;
using Polly.Timeout;

namespace EShopService.Purchasing.Infrastructure.Adapters;

internal sealed class HttpBillingGatewayAdapter : IBillingServicePort
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<HttpBillingGatewayAdapter> _logger;

    public HttpBillingGatewayAdapter(HttpClient httpClient, ILogger<HttpBillingGatewayAdapter> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<PaymentAuthorizationResult> AuthorizePaymentAsync(
        Guid buyerId, decimal amount, string currency, Guid[] purchaseIds, Guid idempotencyKey, CancellationToken ct = default)
    {
        var request = new AuthorizePaymentRequest(
            BuyerId: buyerId,
            TotalAmount: new MoneyDto(amount, currency),
            Allocations: purchaseIds.Select(pid => new AllocationDto(pid)).ToArray());

        var requestContent = JsonSerializer.Serialize(request);
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/authorizations")
        {
            Content = new StringContent(requestContent, System.Text.Encoding.UTF8, "application/json")
        };

        message.Headers.Add("Idempotency-Key", idempotencyKey.ToString());
        AddTraceparentHeader(message);

        try
        {
            using var response = await _httpClient.SendAsync(message, ct);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(ct);
                var result = JsonSerializer.Deserialize<PaymentAuthorizationResponse>(content);
                return new PaymentAuthorizationResult(
                    result!.PaymentId,
                    result.Authorized,
                    result.Status,
                    result.ProviderReference,
                    result.FailureReasonCode,
                    result.ProcessedAtUtc);
            }

            if (response.StatusCode == HttpStatusCode.Conflict ||
                response.StatusCode == HttpStatusCode.UnprocessableEntity ||
                response.StatusCode == HttpStatusCode.BadRequest ||
                response.StatusCode == HttpStatusCode.NotFound)
            {
                // These are deterministic failures - don't retry
                throw new PaymentAuthorizationFailedException(
                    $"Payment authorization failed with status {response.StatusCode}");
            }

            throw new PaymentGatewayUnavailableException("Payment authorization service returned an error");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP request failed for payment authorization");
            throw new PaymentGatewayUnavailableException("Payment authorization service is unavailable", ex);
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogError(ex, "Payment authorization request timed out");
            throw new PaymentGatewayUnavailableException("Payment authorization service timed out", ex);
        }
    }

    public async Task<PaymentDetailsResult?> GetPaymentByIdAsync(Guid paymentId, CancellationToken ct = default)
    {
        var message = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/payments/{paymentId}");
        AddTraceparentHeader(message);

        try
        {
            using var response = await _httpClient.SendAsync(message, ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(ct);
                var result = JsonSerializer.Deserialize<PaymentDetailsResponse>(content);
                return new PaymentDetailsResult(
                    result!.PaymentId,
                    result.BuyerId,
                    result.Amount.Amount,
                    result.Amount.Currency,
                    result.Status,
                    result.InvoiceId,
                    result.CreatedAtUtc);
            }

            throw new PaymentGatewayUnavailableException("Payment details lookup failed");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP request failed for payment details");
            throw new PaymentGatewayUnavailableException("Payment details service is unavailable", ex);
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogError(ex, "Payment details request timed out");
            throw new PaymentGatewayUnavailableException("Payment details service timed out", ex);
        }
    }

    public async Task<RefundResult> IssueRefundAsync(
        Guid paymentId, Guid purchaseId, decimal refundAmount, string currency, string reason, Guid idempotencyKey, CancellationToken ct = default)
    {
        var request = new RefundPaymentRequest(
            PurchaseId: purchaseId,
            RefundAmount: new MoneyDto(refundAmount, currency),
            Reason: reason);

        var requestContent = JsonSerializer.Serialize(request);
        var message = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{paymentId}/refunds")
        {
            Content = new StringContent(requestContent, System.Text.Encoding.UTF8, "application/json")
        };

        message.Headers.Add("Idempotency-Key", idempotencyKey.ToString());
        AddTraceparentHeader(message);

        try
        {
            using var response = await _httpClient.SendAsync(message, ct);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(ct);
                var result = JsonSerializer.Deserialize<RefundResponse>(content);
                return new RefundResult(
                    result!.RefundId,
                    result.PaymentId,
                    result.PurchaseId,
                    result.Amount.Amount,
                    result.Amount.Currency,
                    result.Status,
                    result.RefundedAtUtc);
            }

            if (response.StatusCode == HttpStatusCode.Conflict ||
                response.StatusCode == HttpStatusCode.UnprocessableEntity ||
                response.StatusCode == HttpStatusCode.BadRequest ||
                response.StatusCode == HttpStatusCode.NotFound)
            {
                // These are deterministic failures - don't retry
                throw new PaymentAuthorizationFailedException(
                    $"Refund request failed with status {response.StatusCode}");
            }

            throw new PaymentGatewayUnavailableException("Refund service returned an error");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP request failed for refund");
            throw new PaymentGatewayUnavailableException("Refund service is unavailable", ex);
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogError(ex, "Refund request timed out");
            throw new PaymentGatewayUnavailableException("Refund service timed out", ex);
        }
    }

    private static void AddTraceparentHeader(HttpRequestMessage message)
    {
        // Add W3C traceparent header for distributed tracing
        var traceId = System.Diagnostics.Activity.Current?.Id ?? Activity.Current?.Id ?? System.Diagnostics.Activity.Current?.RootId ?? "00-00000000000000000000000000000000-0000000000000000-00";
        message.Headers.Add("traceparent", traceId);
    }

    // DTO classes for Tolerant Reader pattern
    private sealed record AuthorizePaymentRequest(
        Guid BuyerId,
        MoneyDto TotalAmount,
        AllocationDto[] Allocations);

    private sealed record AllocationDto(Guid PurchaseId);

    private sealed record MoneyDto(decimal Amount, string Currency);

    private sealed record PaymentAuthorizationResponse(
        Guid PaymentId,
        bool Authorized,
        string Status,
        string? ProviderReference,
        string? FailureReasonCode,
        DateTimeOffset ProcessedAtUtc);

    private sealed record PaymentDetailsResponse(
        Guid PaymentId,
        Guid BuyerId,
        MoneyDto Amount,
        string Status,
        string? InvoiceId,
        DateTimeOffset CreatedAtUtc);

    private sealed record RefundPaymentRequest(
        Guid PurchaseId,
        MoneyDto RefundAmount,
        string Reason);

    private sealed record RefundResponse(
        Guid RefundId,
        Guid PaymentId,
        Guid PurchaseId,
        MoneyDto Amount,
        string Status,
        DateTimeOffset RefundedAtUtc);
}
