using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.Users.Features.CreateUser;
using WorkItemTracker.Users.Features.GetUserById;
using WorkItemTracker.Users.Features.PublicApi;
using WorkItemTracker.Users.Infrastructure;
using WorkItemTracker.Users.PublicApi;

namespace WorkItemTracker.Users.Features;

/// <summary>
/// The single entry point the host uses to add the Users module. Every handler is listed here,
/// so the wiring is visible in one place.
/// </summary>
public static class UsersModule
{
    public static IServiceCollection AddUsersModule(this IServiceCollection services)
    {
        services.AddUsersInfrastructure();

        services.AddScoped<ICommandHandler<CreateUserCommand, UserResponse>, CreateUserCommandHandler>();
        services.AddScoped<IQueryHandler<GetUserByIdQuery, UserResponse>, GetUserByIdQueryHandler>();

        services.AddScoped<IUsersModuleApi, UsersModuleApi>();

        return services;
    }
}
