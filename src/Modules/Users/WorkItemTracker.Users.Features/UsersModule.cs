using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.Users.Features.CreateUser;
using WorkItemTracker.Users.Features.GetUserById;
using WorkItemTracker.Users.Features.PublicApi;
using WorkItemTracker.Users.Infrastructure;
using WorkItemTracker.Users.Infrastructure.Persistence;
using WorkItemTracker.Users.PublicApi;

namespace WorkItemTracker.Users.Features;

/// <summary>
/// The single entry point the host uses to add the Users module. Every handler is listed here,
/// so the wiring is visible in one place.
/// </summary>
public static class UsersModule
{
    public static IServiceCollection AddUsersModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(UsersInfrastructureExtensions.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"The Users module needs the connection string 'ConnectionStrings:{UsersInfrastructureExtensions.ConnectionStringName}'.");
        }

        services.AddUsersInfrastructure(connectionString);

        services.AddScoped<ICommandHandler<CreateUserCommand, UserResponse>, CreateUserCommandHandler>();
        services.AddScoped<IQueryHandler<GetUserByIdQuery, UserResponse>, GetUserByIdQueryHandler>();

        services.AddScoped<IUsersModuleApi, UsersModuleApi>();

        return services;
    }

    /// <summary>
    /// Applies the Users migrations (schema <c>users</c>) when the service starts. Safe while one instance
    /// runs (docs/adr/0002). Migrating also creates the database when it does not exist yet.
    /// </summary>
    public static async Task MigrateUsersModuleAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
