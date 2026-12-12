using EShopService.Billing.Infrastructure.Acl.ExternalContracts;

namespace EShopService.Billing.Infrastructure.Acl;

internal sealed class GatewayBusinessException : Exception
{
    public GatewayError_DTO Error { get; }

    public GatewayBusinessException(GatewayError_DTO error)
        : base($"The payment gateway returned business error '{error.code}'.") =>
        Error = error;
}
