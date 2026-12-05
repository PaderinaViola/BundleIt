namespace EShopService.Billing.Infrastructure.Persistence.Entities;

public sealed class IdempotentRequest
{
    public Guid Id { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string PayloadHash { get; set; } = string.Empty;
    public int ResponseStatusCode { get; set; }
    public string ResponseBodyJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}
