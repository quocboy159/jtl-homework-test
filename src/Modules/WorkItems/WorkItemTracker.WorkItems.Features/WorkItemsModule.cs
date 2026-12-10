using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.WorkItems.Features.CreateWorkItem;
using WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee;
using WorkItemTracker.WorkItems.Features.Shared;
using WorkItemTracker.WorkItems.Infrastructure;

namespace WorkItemTracker.WorkItems.Features;

/// <summary>
/// The single entry point the host uses to add the WorkItems module. Every handler is listed here,
/// so the wiring is visible in one place. <c>IUsersModuleApi</c> is registered by the Users module.
/// </summary>
public static class WorkItemsModule
{
    public static IServiceCollection AddWorkItemsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(WorkItemsInfrastructureExtensions.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"The WorkItems module needs the connection string 'ConnectionStrings:{WorkItemsInfrastructureExtensions.ConnectionStringName}'.");
        }

        services.AddWorkItemsInfrastructure(connectionString);
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<ICommandHandler<CreateWorkItemCommand, WorkItemResponse>, CreateWorkItemCommandHandler>();
        services.AddScoped<
            IQueryHandler<GetWorkItemsByAssigneeQuery, IReadOnlyList<WorkItemResponse>>,
            GetWorkItemsByAssigneeQueryHandler>();

        return services;
    }
}
