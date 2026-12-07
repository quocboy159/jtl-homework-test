namespace WorkItemTracker.WorkItems.Domain;

/// <summary>The identifier of a <see cref="WorkItem"/>. Created by the server.</summary>
public readonly record struct WorkItemId(Guid Value)
{
    public static WorkItemId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
