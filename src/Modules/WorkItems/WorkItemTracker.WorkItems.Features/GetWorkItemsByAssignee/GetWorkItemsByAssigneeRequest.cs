namespace WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee;

/// <summary>The query string of <c>GET /work-items?assigneeId={id}</c>.</summary>
public sealed record GetWorkItemsByAssigneeRequest(Guid AssigneeId);
