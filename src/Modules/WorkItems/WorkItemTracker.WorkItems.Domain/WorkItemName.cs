using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.WorkItems.Domain;

/// <summary>The name of a work item. Always trimmed and between 1 and 200 characters.</summary>
public sealed record WorkItemName
{
    public const int MaxLength = 200;

    private WorkItemName(string value) => Value = value;

    public string Value { get; }

    public static Result<WorkItemName> Create(string? value)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return WorkItemErrors.NameEmpty;
        }

        if (trimmed.Length > MaxLength)
        {
            return WorkItemErrors.NameTooLong;
        }

        return new WorkItemName(trimmed);
    }

    /// <summary>Rebuilds a name that was valid when it was saved. Only the persistence layer calls this.</summary>
    internal static WorkItemName FromDatabase(string value) => new(value);

    public override string ToString() => Value;
}
