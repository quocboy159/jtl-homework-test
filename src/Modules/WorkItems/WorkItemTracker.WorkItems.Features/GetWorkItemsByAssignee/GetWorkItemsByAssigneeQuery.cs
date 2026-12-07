using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features.Shared;

namespace WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee;

public sealed record GetWorkItemsByAssigneeQuery(AssigneeId AssigneeId) : IQuery<IReadOnlyList<WorkItemResponse>>;
