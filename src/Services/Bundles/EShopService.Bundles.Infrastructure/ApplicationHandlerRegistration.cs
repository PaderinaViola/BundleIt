using EShopService.Bundles.Application.Abstractions.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace EShopService.Bundles.Infrastructure;

public static class ApplicationHandlerRegistration
{
    public static IServiceCollection AddApplicationHandlers(this IServiceCollection services)
    {
        var handlerTypes = typeof(ICommandHandler<,>).Assembly
            .GetTypes()
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .SelectMany(type => type.GetInterfaces()
                .Where(service => service.IsGenericType &&
                    (service.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) ||
                     service.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)))
                .Select(service => new { Service = service, Implementation = type }));

        foreach (var handler in handlerTypes)
            services.AddScoped(handler.Service, handler.Implementation);

        return services;
    }
}
