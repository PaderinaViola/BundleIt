namespace EShopService.Billing.Infrastructure.Acl.ExternalContracts;

internal sealed class GatewayChargeRequest_DTO
{
    public long amount { get; init; }
    public string currency { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> metadata { get; init; } =
        new Dictionary<string, string>();
    public string idempotency_key { get; init; } = string.Empty;
}

internal sealed class GatewayRefundResponse_DTO
{
    public string id { get; init; } = string.Empty;
    public long amount { get; init; }
    public string currency { get; init; } = string.Empty;
    public DateTimeOffset processed_at { get; init; }
}

internal sealed class GatewayRefundRequest_DTO
{
    public long amount { get; init; }
    public string currency { get; init; } = string.Empty;
    public string payment_id { get; init; } = string.Empty;
    public string idempotency_key { get; init; } = string.Empty;
}

internal sealed class GatewayChargeResponse_DTO
{
    public string id { get; init; } = string.Empty;
    public string status { get; init; } = string.Empty;
    public long amount_received { get; init; }
    public string currency { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, string> metadata { get; init; } =
        new Dictionary<string, string>();
    public DateTimeOffset processed_at { get; init; }
}

internal sealed class GatewayError_DTO
{
    public string code { get; init; } = string.Empty;
    public string? decline_code { get; init; }
    public int? http_status { get; init; }
    public long? amount_received { get; init; }
    public string? currency { get; init; }
}
