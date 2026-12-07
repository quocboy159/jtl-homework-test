using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.WorkItems.Domain;

/// <summary>
/// Every expected failure of the WorkItems module. Codes are stable and follow "WorkItems.&lt;Name&gt;".
/// </summary>
public static class WorkItemErrors
{
    public static readonly Error NameEmpty =
        Error.Validation("WorkItems.NameEmpty", "Work item name must not be empty.");

    public static readonly Error NameTooLong =
        Error.Validation("WorkItems.NameTooLong", $"Work item name must be at most {WorkItemName.MaxLength} characters.");

    public static readonly Error AssigneeEmpty =
        Error.Validation("WorkItems.AssigneeEmpty", "Assignee identifier must not be empty.");

    public static Error AssigneeNotFound(Guid assigneeId) =>
        Error.NotFound("WorkItems.AssigneeNotFound", $"User '{assigneeId}' was not found.");
}
