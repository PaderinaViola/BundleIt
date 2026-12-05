using EShopService.Billing.Application.Ports;
using EShopService.Billing.Infrastructure.Acl;
using EShopService.Billing.Infrastructure.Persistence;
using EShopService.Billing.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EShopService.Billing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Configure DbContext
        var useInMemory = configuration.GetValue<bool>("UseInMemoryDatabase", false);
        if (useInMemory)
        {
            services.AddDbContext<BillingDbContext>(options =>
                options.UseInMemoryDatabase("BillingDb"));
        }
        else
        {
            var connectionString = configuration.GetConnectionString("BillingDb") 
                ?? "Server=localhost;Database=EShopService_Billing;Trusted_Connection=true;";
            services.AddDbContext<BillingDbContext>(options =>
                options.UseSqlServer(connectionString, sqlOptions =>
                    sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "billing")));
        }

        services.AddScoped<PaymentGatewayTranslator>();
        services.AddHttpClient<PaymentGatewayAdapter>(client =>
        {
            var baseAddress = configuration["PaymentGateway:BaseAddress"];
            if (!string.IsNullOrWhiteSpace(baseAddress))
                client.BaseAddress = new Uri(baseAddress, UriKind.Absolute);
        });
        services.AddScoped<IPaymentGatewayPort, PaymentGatewayAcl>();
        services.AddScoped<IIdempotencyService, IdempotencyService>();
        services.AddHostedService<OutboxMessagePublisher>();

        return services;
    }
}

