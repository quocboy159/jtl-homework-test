namespace WorkItemTracker.WorkItems.Domain;

/// <summary>The identifier of a <see cref="WorkItem"/>. Created by the server.</summary>
public readonly record struct WorkItemId(Guid Value) : IComparable<WorkItemId>
{
    public static WorkItemId New() => new(Guid.NewGuid());

    /// <summary>Gives work items created at the same instant a fixed order.</summary>
    public int CompareTo(WorkItemId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
