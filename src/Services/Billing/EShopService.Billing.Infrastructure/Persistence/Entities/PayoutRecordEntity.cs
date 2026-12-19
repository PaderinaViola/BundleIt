namespace EShopService.Billing.Infrastructure.Persistence.Entities;

internal sealed class PayoutRecordEntity
{
    public Guid PayoutId { get; set; }
    public Guid ArtistId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset RequestedAtUtc { get; set; }
}
