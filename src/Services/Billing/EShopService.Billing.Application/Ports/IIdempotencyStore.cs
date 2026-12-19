namespace EShopService.Billing.Application.Ports;

public interface IIdempotencyStore
{
    Task<StoredIdempotentResponse> ExecuteAsync(
        Guid idempotencyKey,
        string requestPath,
        string requestPayloadHash,
        Func<CancellationToken, Task<StoredIdempotentResponse>> execute,
        CancellationToken cancellationToken = default);
}
