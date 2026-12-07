using System.Reflection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Shipments.Api.After;

public interface IEndpointModule
{
    void MapEndpoints(IEndpointRouteBuilder app);
}

public static class EndpointModuleExtensions
{
    public static IServiceCollection AddEndpointModules(this IServiceCollection services, Assembly assembly)
    {
        var modules = assembly.DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false } && type.IsAssignableTo(typeof(IEndpointModule)))
            .Select(type => ServiceDescriptor.Singleton(typeof(IEndpointModule), type));

        services.TryAddEnumerable(modules);
        return services;
    }

    public static IEndpointRouteBuilder MapEndpointModules(this WebApplication app)
    {
        foreach (var module in app.Services.GetRequiredService<IEnumerable<IEndpointModule>>())
        {
            module.MapEndpoints(app);
        }

        return app;
    }
}
