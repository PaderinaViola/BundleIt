using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EShopService.Billing.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace EShopService.Billing.IntegrationTests.Endpoints;

[Collection(BillingIntegrationCollection.Name)]
public sealed class BillingEndpointsIntegrationTests
{
    private readonly BillingContainerFactory _factory;

    public BillingEndpointsIntegrationTests(BillingContainerFactory factory) => _factory = factory;

    [Fact]
    public async Task AuthorizePayment_AndGetById_PersistsToSqlServerAndReturnsStringEnums()
    {
        using var client = _factory.CreateClient();
        var buyerId = Guid.NewGuid();
        var purchaseId = Guid.NewGuid();
        var bundleId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid();

        var requestJson = BuildAuthorizePaymentPayload(buyerId, purchaseId, bundleId, 25.00m);

        using var postRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/authorizations")
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json")
        };
        postRequest.Headers.Add("Idempotency-Key", idempotencyKey.ToString("D"));

        using var postResponse = await client.SendAsync(postRequest);
        var postBody = await postResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);
        Assert.True(postResponse.Headers.TryGetValues("Idempotent-Replayed", out var replayedValues));
        Assert.Equal("false", replayedValues.Single());

        using var postDoc = JsonDocument.Parse(postBody);
        var postRoot = postDoc.RootElement;

        Assert.True(postRoot.TryGetProperty("paymentId", out var paymentIdProp));
        Assert.True(Guid.TryParse(paymentIdProp.GetString(), out var paymentId));
        Assert.NotEqual(Guid.Empty, paymentId);

        Assert.True(postRoot.TryGetProperty("authorized", out var authorizedProp));
        Assert.True(authorizedProp.GetBoolean());

        Assert.True(postRoot.TryGetProperty("status", out var statusProp));
        Assert.Equal(JsonValueKind.String, statusProp.ValueKind);
        Assert.Equal("Captured", statusProp.GetString());

        Assert.True(postRoot.TryGetProperty("processedAtUtc", out var processedAtProp));
        Assert.Equal(JsonValueKind.String, processedAtProp.ValueKind);

        using var getResponse = await client.GetAsync($"/api/v1/payments/{paymentId:D}");
        var getBody = await getResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        using var getDoc = JsonDocument.Parse(getBody);
        var getRoot = getDoc.RootElement;

        Assert.Equal(paymentId, getRoot.GetProperty("paymentId").GetGuid());
        Assert.Equal(buyerId, getRoot.GetProperty("buyerId").GetGuid());
        Assert.Equal(25.00m, getRoot.GetProperty("totalAmount").GetProperty("amount").GetDecimal());
        Assert.Equal("EUR", getRoot.GetProperty("totalAmount").GetProperty("currency").GetString());

        var getStatusProp = getRoot.GetProperty("status");
        Assert.Equal(JsonValueKind.String, getStatusProp.ValueKind);
        Assert.Equal("Captured", getStatusProp.GetString());
    }

    [Fact]
    public async Task AuthorizePayment_ReplaysSamePayloadAndRejectsTamperedPayloadWith422ProblemDetails()
    {
        using var client = _factory.CreateClient();
        var buyerId = Guid.NewGuid();
        var purchaseId = Guid.NewGuid();
        var bundleId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid();

        var originalPayload = BuildAuthorizePaymentPayload(buyerId, purchaseId, bundleId, 40.00m);

        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/authorizations")
        {
            Content = new StringContent(originalPayload, Encoding.UTF8, "application/json")
        };
        firstRequest.Headers.Add("Idempotency-Key", idempotencyKey.ToString("D"));

        using var firstResponse = await client.SendAsync(firstRequest);
        var firstBody = await firstResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        using var firstDoc = JsonDocument.Parse(firstBody);
        var firstPaymentId = firstDoc.RootElement.GetProperty("paymentId").GetGuid();

        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/authorizations")
        {
            Content = new StringContent(originalPayload, Encoding.UTF8, "application/json")
        };
        replayRequest.Headers.Add("Idempotency-Key", idempotencyKey.ToString("D"));

        using var replayResponse = await client.SendAsync(replayRequest);
        var replayBody = await replayResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
        Assert.True(replayResponse.Headers.TryGetValues("Idempotent-Replayed", out var replayHeader));
        Assert.Equal("true", replayHeader.Single());

        using var replayDoc = JsonDocument.Parse(replayBody);
        var replayPaymentId = replayDoc.RootElement.GetProperty("paymentId").GetGuid();
        Assert.Equal(firstPaymentId, replayPaymentId);

        var tamperedPayload = BuildAuthorizePaymentPayload(buyerId, purchaseId, bundleId, 55.00m);
        using var tamperedRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/authorizations")
        {
            Content = new StringContent(tamperedPayload, Encoding.UTF8, "application/json")
        };
        tamperedRequest.Headers.Add("Idempotency-Key", idempotencyKey.ToString("D"));

        using var tamperedResponse = await client.SendAsync(tamperedRequest);
        var tamperedBody = await tamperedResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, tamperedResponse.StatusCode);
        Assert.Equal("application/problem+json", tamperedResponse.Content.Headers.ContentType?.MediaType);

        using var problemDoc = JsonDocument.Parse(tamperedBody);
        var problemRoot = problemDoc.RootElement;
        Assert.Equal(422, problemRoot.GetProperty("status").GetInt32());
        Assert.Equal("idempotency.payload_mismatch", problemRoot.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task DistributedCache_WritesAndReadsJsonPayloadViaLiveRedisContainer()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();

        var cacheKey = $"billing:test:{Guid.NewGuid():N}";
        var payload = JsonSerializer.Serialize(new
        {
            CorrelationId = Guid.NewGuid(),
            Status = "Captured",
            Amount = 25.00m
        });

        await cache.SetStringAsync(
            cacheKey,
            payload,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            });

        var roundTripped = await cache.GetStringAsync(cacheKey);
        Assert.Equal(payload, roundTripped);
    }

    private static string BuildAuthorizePaymentPayload(
        Guid buyerId,
        Guid purchaseId,
        Guid bundleId,
        decimal amount)
    {
        return JsonSerializer.Serialize(new
        {
            buyerId,
            totalAmount = new { amount, currency = "EUR" },
            paymentMethodToken = "pm_tok_visa_4242_sandbox_991a",
            allocations = new[]
            {
                new
                {
                    purchaseId,
                    bundleId,
                    licenseType = "Personal",
                    quantity = 1,
                    allocatedAmount = new { amount, currency = "EUR" }
                }
            }
        });
    }
}

