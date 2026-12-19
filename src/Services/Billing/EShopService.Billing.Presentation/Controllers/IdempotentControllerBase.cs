using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EShopService.Billing.Presentation.Controllers;

public abstract class IdempotentControllerBase : ControllerBase
{
    private static readonly JsonSerializerOptions CanonicalJsonOptions = CreateJsonOptions();
    private readonly IIdempotencyStore _idempotencyStore;

    protected IdempotentControllerBase(IIdempotencyStore idempotencyStore) => _idempotencyStore = idempotencyStore;

    protected async Task<IActionResult> ExecuteIdempotentAsync<TRequest, TResponse>(
        TRequest request,
        string? idempotencyKeyHeader,
        int successStatusCode,
        Func<CancellationToken, Task<TResponse>> execute,
        CancellationToken cancellationToken,
        Func<TResponse, string>? locationHeader = null)
        where TResponse : class
    {
        if (string.IsNullOrWhiteSpace(idempotencyKeyHeader))
            throw new MissingIdempotencyKeyException();
        if (!Guid.TryParse(idempotencyKeyHeader, out var idempotencyKey) || idempotencyKey == Guid.Empty)
            throw new InvalidIdempotencyKeyException();

        var canonicalPayload = JsonSerializer.Serialize(request, CanonicalJsonOptions);
        var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalPayload)))
            .ToLowerInvariant();
        var requestPath = Request.Path.Value ?? string.Empty;

        var storedResponse = await _idempotencyStore.ExecuteAsync(
            idempotencyKey,
            requestPath,
            payloadHash,
            async token => new StoredIdempotentResponse(
                successStatusCode,
                JsonSerializer.Serialize(await execute(token), CanonicalJsonOptions),
                IsReplay: false),
            cancellationToken);

        Response.Headers["Idempotent-Replayed"] = storedResponse.IsReplay ? "true" : "false";
        if (locationHeader is not null)
        {
            var response = JsonSerializer.Deserialize<TResponse>(storedResponse.ResponseBodyJson, CanonicalJsonOptions)
                ?? throw new InvalidOperationException("The stored idempotent response could not be deserialized.");
            Response.Headers.Location = locationHeader(response);
        }

        return new ContentResult
        {
            StatusCode = storedResponse.StatusCode,
            ContentType = "application/json; charset=utf-8",
            Content = storedResponse.ResponseBodyJson
        };
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }
}
