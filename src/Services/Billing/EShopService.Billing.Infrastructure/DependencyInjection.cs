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
    public static IServiceCollection AddBillingInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var useInMemory = configuration.GetValue<bool>("Persistence:UseInMemoryDatabase", false);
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

        services.AddScoped<IBillingRecordStore, SqlBillingRecordStore>();
        services.AddScoped<IIdempotencyStore, SqlIdempotencyStore>();

        var redisConnectionString = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
                options.InstanceName = "eshop:billing:";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        var paymentGatewayBaseAddress = configuration["PaymentGateway:BaseAddress"];
        if (Uri.TryCreate(paymentGatewayBaseAddress, UriKind.Absolute, out var paymentGatewayUri))
        {
            services.AddScoped<PaymentGatewayTranslator>();
            services.AddHttpClient<PaymentGatewayAdapter>(client => client.BaseAddress = paymentGatewayUri);
            services.AddScoped<IPaymentGatewayPort, PaymentGatewayAcl>();
        }
        else
        {
            services.AddScoped<IPaymentGatewayPort, DeterministicPaymentGateway>();
        }

        services.AddHostedService<OutboxMessagePublisher>();

        return services;
    }

    public static async Task ApplyBillingMigrationsAsync(this IServiceProvider serviceProvider)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
        if (db.Database.IsRelational())
            await db.Database.MigrateAsync();
        else
            await db.Database.EnsureCreatedAsync();
    }
}

