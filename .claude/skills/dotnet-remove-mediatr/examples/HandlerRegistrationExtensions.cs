using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Modules.Common.Features.Events;

namespace Modules.Common.Features.Handlers;

public static class HandlerRegistrationExtensions
{
    public static IServiceCollection AddHandlersFromAssembly(this IServiceCollection services, Assembly assembly)
    {
        var types = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false })
            .ToList();

        foreach (var type in types.Where(t => t.IsAssignableTo(typeof(IHandler))))
        {
            var handlerInterface = type.GetInterfaces()
                .FirstOrDefault(i => i != typeof(IHandler) && i.IsAssignableTo(typeof(IHandler)));

            services.AddScoped(handlerInterface ?? type, type);
        }

        foreach (var type in types)
        {
            var eventHandlerInterfaces = type.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEventHandler<>));

            foreach (var eventHandlerInterface in eventHandlerInterfaces)
            {
                services.AddScoped(eventHandlerInterface, type);
            }
        }

        return services;
    }
}
