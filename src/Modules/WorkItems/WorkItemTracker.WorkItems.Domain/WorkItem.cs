using WorkItemTracker.SharedKernel.Domain;

namespace WorkItemTracker.WorkItems.Domain;

/// <summary>
/// A piece of work assigned to one user. The aggregate root of the WorkItems module.
/// It can only be created with a valid name and assignee, so an invalid work item cannot exist.
/// </summary>
public sealed class WorkItem : AggregateRoot<WorkItemId>
{
    private WorkItem(WorkItemId id, WorkItemName name, AssigneeId assigneeId, DateTimeOffset createdAtUtc)
        : base(id)
    {
        Name = name;
        AssigneeId = assigneeId;
        CreatedAtUtc = createdAtUtc;
    }

    // Used by Entity Framework Core when it reads a work item from the database.
    private WorkItem()
        : base(default) => Name = null!;

    public WorkItemName Name { get; private set; }

    public AssigneeId AssigneeId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <param name="name">A name that already passed <see cref="WorkItemName.Create"/>.</param>
    /// <param name="assigneeId">An assignee that already passed <see cref="AssigneeId.Create"/>.</param>
    /// <param name="createdAtUtc">The current time, from the caller's clock, so tests can fix it.</param>
    public static WorkItem Create(WorkItemName name, AssigneeId assigneeId, DateTimeOffset createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (assigneeId == default)
        {
            throw new ArgumentException("An assignee must be created through AssigneeId.Create.", nameof(assigneeId));
        }

        return new WorkItem(WorkItemId.New(), name, assigneeId, createdAtUtc.ToUniversalTime());
    }
}
