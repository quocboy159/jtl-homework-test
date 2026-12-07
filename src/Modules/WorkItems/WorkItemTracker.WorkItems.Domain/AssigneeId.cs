using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.WorkItems.Domain;

/// <summary>
/// The user a work item is assigned to, in the WorkItems module's own words. It deliberately does not reuse
/// the Users module's <c>UserId</c>: WorkItems depends on Users only through its public contract.
/// </summary>
public readonly record struct AssigneeId
{
    private AssigneeId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<AssigneeId> Create(Guid value) =>
        value == Guid.Empty ? WorkItemErrors.AssigneeEmpty : new AssigneeId(value);

    /// <summary>Rebuilds a value that was valid when it was saved. Only the persistence layer calls this.</summary>
    internal static AssigneeId FromDatabase(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
