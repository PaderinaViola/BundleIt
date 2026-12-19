using Microsoft.Extensions.DependencyInjection;
using EShopService.Billing.Application.CommandHandlers;
using EShopService.Billing.Application.QueryHandlers;

namespace EShopService.Billing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthorizePaymentCommandHandler>();
        services.AddScoped<GetPaymentByIdQueryHandler>();
        services.AddScoped<IssueRefundCommandHandler>();
        services.AddScoped<RequestPayoutCommandHandler>();
        services.AddScoped<IBillingService, BillingService>();

        return services;
    }
}

