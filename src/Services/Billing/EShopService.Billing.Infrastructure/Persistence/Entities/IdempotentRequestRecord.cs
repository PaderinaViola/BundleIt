namespace EShopService.Billing.Infrastructure.Persistence.Entities;

internal sealed class IdempotentRequestRecord
{
    public Guid IdempotencyKey { get; set; }
    public string RequestPath { get; set; } = string.Empty;
    public string RequestPayloadHash { get; set; } = string.Empty;
    public int ResponseStatusCode { get; set; }
    public string ResponseBodyJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
}
