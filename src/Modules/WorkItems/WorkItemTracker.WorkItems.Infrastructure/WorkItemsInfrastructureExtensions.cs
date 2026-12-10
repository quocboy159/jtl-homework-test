using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.WorkItems.Infrastructure;

public static class WorkItemsInfrastructureExtensions
{
    /// <summary>The name under <c>ConnectionStrings</c> in the configuration (docs/specification.md, Persistence).</summary>
    public const string ConnectionStringName = "WorkItemTracker";

    private const string DatabaseName = "work-items";

    public static IServiceCollection AddWorkItemsInfrastructure(this IServiceCollection services, string connectionString)
    {
        // CR-001 step 11 only requires the connection string; step 13 replaces the in-memory provider with PostgreSQL.
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        // One database root per application instance: each test host gets its own empty data.
        services.TryAddSingleton<InMemoryDatabaseRoot>();

        services.AddDbContext<WorkItemsDbContext>((serviceProvider, options) =>
            options.UseInMemoryDatabase(DatabaseName, serviceProvider.GetRequiredService<InMemoryDatabaseRoot>()));

        services.AddScoped<IWorkItemRepository, WorkItemRepository>();

        return services;
    }
}
