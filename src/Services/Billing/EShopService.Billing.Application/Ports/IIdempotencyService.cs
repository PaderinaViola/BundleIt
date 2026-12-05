namespace EShopService.Billing.Application.Ports;

public interface IIdempotencyService
{
    Task<(bool Exists, int? StatusCode, string? ResponseBody)> CheckIdempotencyAsync(
        Guid idempotencyKey, string endpoint, string payloadHash, CancellationToken ct = default);

    Task RecordIdempotentRequestAsync(
        Guid idempotencyKey, string endpoint, string payloadHash, int statusCode, string responseBody, CancellationToken ct = default);
}
