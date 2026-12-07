using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.WorkItems.Features.Shared;

namespace WorkItemTracker.WorkItems.Features.CreateWorkItem;

/// <summary>Creates a work item. Carries raw input; the domain decides whether it is valid.</summary>
public sealed record CreateWorkItemCommand(string Name, Guid AssigneeId) : ICommand<WorkItemResponse>;
