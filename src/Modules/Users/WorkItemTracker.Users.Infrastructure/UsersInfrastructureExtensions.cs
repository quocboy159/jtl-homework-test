using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.Infrastructure;

public static class UsersInfrastructureExtensions
{
    private const string DatabaseName = "users";

    public static IServiceCollection AddUsersInfrastructure(this IServiceCollection services)
    {
        // One database root per application instance: each test host gets its own empty data,
        // while requests inside one running service share it.
        services.TryAddSingleton<InMemoryDatabaseRoot>();

        services.AddDbContext<UsersDbContext>((serviceProvider, options) =>
            options.UseInMemoryDatabase(DatabaseName, serviceProvider.GetRequiredService<InMemoryDatabaseRoot>()));

        services.AddScoped<IUserRepository, UserRepository>();

        return services;
    }
}
