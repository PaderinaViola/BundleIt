namespace EShopService.Billing.Application.Ports;

public sealed record StoredIdempotentResponse(int StatusCode, string ResponseBodyJson, bool IsReplay);
