namespace WorkItemTracker.WorkItems.Features.Shared;

/// <summary>
/// A work item as the web contract shows it. Returned by <c>POST /work-items</c> and, in a list,
/// by <c>GET /work-items?assigneeId=</c>.
/// </summary>
public sealed record WorkItemResponse(Guid Id, string Name, Guid AssigneeId, DateTimeOffset CreatedAtUtc);
