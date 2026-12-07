using Asp.Versioning;
using Asp.Versioning.Builder;

namespace Shipments.Api.After;

public static class ApiVersioningSetup
{
    // Asp.Versioning.Http 10.2.3, Asp.Versioning.Mvc.ApiExplorer 10.2.1, Asp.Versioning.OpenApi 10.2.3
    public static IServiceCollection AddShipmentApiVersioning(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            })
            .AddOpenApi();

        return services;
    }

    public static RouteGroupBuilder MapVersionedShipmentsGroup(this IEndpointRouteBuilder app)
    {
        ApiVersionSet versions = app.NewApiVersionSet("Shipments")
            .HasApiVersion(new ApiVersion(1))
            .HasApiVersion(new ApiVersion(2))
            .ReportApiVersions()
            .Build();

        return app.MapGroup("/api/v{version:apiVersion}/shipments")
            .WithApiVersionSet(versions)
            .WithTags("Shipments");
    }
}
