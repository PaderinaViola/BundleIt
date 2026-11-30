namespace EShopService.Billing.Infrastructure.Acl.ExternalContracts;

internal sealed class GatewayChargeRequestDto
{
    public long amount { get; init; }
    public string currency { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> metadata { get; init; } =
        new Dictionary<string, string>();
    public string idempotency_key { get; init; } = string.Empty;
}

internal sealed class GatewayRefundResponseDto
{
    public string id { get; init; } = string.Empty;
    public long amount { get; init; }
    public string currency { get; init; } = string.Empty;
    public DateTimeOffset processed_at { get; init; }
}

internal sealed class GatewayRefundRequestDto
{
    public long amount { get; init; }
    public string currency { get; init; } = string.Empty;
    public string payment_id { get; init; } = string.Empty;
    public string idempotency_key { get; init; } = string.Empty;
}

internal sealed class GatewayChargeResponseDto
{
    public string id { get; init; } = string.Empty;
    public string status { get; init; } = string.Empty;
    public long amount_received { get; init; }
    public string currency { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> metadata { get; init; } =
        new Dictionary<string, string>();
    public DateTimeOffset processed_at { get; init; }
}

internal sealed class GatewayErrorResponseDto
{
    public string code { get; init; } = string.Empty;
    public string? decline_code { get; init; }
    public int? http_status { get; init; }
    public long? amount_received { get; init; }
    public string? currency { get; init; }
}
