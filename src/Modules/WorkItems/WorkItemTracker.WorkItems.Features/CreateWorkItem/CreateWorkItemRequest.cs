namespace WorkItemTracker.WorkItems.Features.CreateWorkItem;

/// <summary>The body of <c>POST /work-items</c>.</summary>
public sealed record CreateWorkItemRequest(string Name, Guid AssigneeId);
