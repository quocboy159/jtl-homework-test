using System.Reflection;
using WorkItemTracker.SharedKernel.Endpoints;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features;
using WorkItemTracker.Users.Infrastructure.Persistence;
using WorkItemTracker.Users.PublicApi;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.ArchitectureTests;

/// <summary>One public type per project, used only to find its assembly.</summary>
internal static class Modules
{
    public static readonly Assembly SharedKernel = typeof(Result).Assembly;
    public static readonly Assembly SharedKernelEndpoints = typeof(EndpointResultExtensions).Assembly;

    public static readonly Assembly UsersDomain = typeof(User).Assembly;
    public static readonly Assembly UsersInfrastructure = typeof(UsersDbContext).Assembly;
    public static readonly Assembly UsersFeatures = typeof(UsersModule).Assembly;
    public static readonly Assembly UsersPublicApi = typeof(IUsersModuleApi).Assembly;

    public static readonly Assembly WorkItemsDomain = typeof(WorkItem).Assembly;
    public static readonly Assembly WorkItemsInfrastructure = typeof(WorkItemsDbContext).Assembly;
    public static readonly Assembly WorkItemsFeatures = typeof(WorkItemsModule).Assembly;

    public static readonly Assembly[] Users = [UsersDomain, UsersInfrastructure, UsersFeatures, UsersPublicApi];
    public static readonly Assembly[] WorkItems = [WorkItemsDomain, WorkItemsInfrastructure, WorkItemsFeatures];
}
