using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.Infrastructure;

public static class UsersInfrastructureExtensions
{
    /// <summary>The name under <c>ConnectionStrings</c> in the configuration (docs/specification.md, Persistence).</summary>
    public const string ConnectionStringName = "WorkItemTracker";

    public static IServiceCollection AddUsersInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<UsersDbContext>(options => UsePostgreSql(options, connectionString));
        services.AddScoped<IUserRepository, UserRepository>();

        return services;
    }

    /// <summary>
    /// The one place that configures the provider, used at run time and by <c>dotnet ef</c>
    /// (<see cref="UsersDbContextDesignTimeFactory"/>). The migration history stays in the module's own schema.
    /// </summary>
    internal static DbContextOptionsBuilder UsePostgreSql(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, UsersDbContext.Schema));
}
