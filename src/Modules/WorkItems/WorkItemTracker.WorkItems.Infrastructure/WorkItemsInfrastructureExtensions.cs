using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.WorkItems.Infrastructure;

public static class WorkItemsInfrastructureExtensions
{
    /// <summary>The name under <c>ConnectionStrings</c> in the configuration (docs/specification.md, Persistence).</summary>
    public const string ConnectionStringName = "WorkItemTracker";

    public static IServiceCollection AddWorkItemsInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<WorkItemsDbContext>(options => UsePostgreSql(options, connectionString));
        services.AddScoped<IWorkItemRepository, WorkItemRepository>();

        return services;
    }

    /// <summary>
    /// The one place that configures the provider, used at run time and by <c>dotnet ef</c>
    /// (<see cref="WorkItemsDbContextDesignTimeFactory"/>). The migration history stays in the module's own schema.
    /// </summary>
    internal static DbContextOptionsBuilder UsePostgreSql(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, WorkItemsDbContext.Schema));
}
