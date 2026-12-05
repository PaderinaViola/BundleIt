using EShopService.Purchasing.Application.Ports;
using EShopService.Purchasing.Infrastructure.Adapters;
using EShopService.Purchasing.Infrastructure.Resilience;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly.CircuitBreaker;

namespace EShopService.Purchasing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPurchasingInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var useRemoteBillingService = configuration.GetValue<bool>("Billing:UseRemoteService", false);

        if (useRemoteBillingService)
        {
            // Use HTTP adapter with Polly resilience pipeline
            var billingBaseUrl = configuration["Billing:BaseUrl"] ?? "http://localhost:5186";

            services.AddHttpClient<HttpBillingGatewayAdapter>(client =>
            {
                client.BaseAddress = new Uri(billingBaseUrl, UriKind.Absolute);
                client.Timeout = TimeSpan.FromMilliseconds(10000); // Allow headroom for Polly policies
            })
            .AddResilienceHandler("BillingService", static builder =>
            {
                // Apply the Polly v8 resilience pipeline
                var pipeline = BillingServiceResiliencePolicies.BuildBillingServicePipeline();
                builder.AddPipeline(pipeline);
            });

            services.AddScoped<IBillingServicePort>(sp =>
                sp.GetRequiredService<HttpBillingGatewayAdapter>());
        }
        else
        {
            // Use in-process adapter (legacy path during Strangler Fig migration)
            services.AddScoped<IBillingServicePort, InProcessBillingAdapter>();
        }

        return services;
    }
}
