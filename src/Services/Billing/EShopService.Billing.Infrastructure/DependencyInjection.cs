using EShopService.Billing.Application.Ports;
using EShopService.Billing.Infrastructure.Acl;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EShopService.Billing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<PaymentGatewayTranslator>();
        services.AddHttpClient<PaymentGatewayAdapter>(client =>
        {
            var baseAddress = configuration["PaymentGateway:BaseAddress"];
            if (!string.IsNullOrWhiteSpace(baseAddress))
                client.BaseAddress = new Uri(baseAddress, UriKind.Absolute);
        });
        services.AddScoped<IPaymentGatewayPort, PaymentGatewayAcl>();

        return services;
    }
}
