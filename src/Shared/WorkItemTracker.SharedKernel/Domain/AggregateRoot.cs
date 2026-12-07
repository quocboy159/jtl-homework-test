namespace WorkItemTracker.SharedKernel.Domain;

/// <summary>
/// The entry point to a cluster of domain objects that is loaded, changed and saved as one unit.
/// Only aggregate roots are created and persisted by command handlers. It adds no members on purpose:
/// it marks which entities a repository may save, and is the place for domain events once a module needs them.
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>
    where TId : struct, IEquatable<TId>
{
    protected AggregateRoot(TId id)
        : base(id)
    {
    }
}
