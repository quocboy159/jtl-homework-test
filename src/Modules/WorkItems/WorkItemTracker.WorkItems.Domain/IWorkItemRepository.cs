namespace WorkItemTracker.WorkItems.Domain;

/// <summary>
/// Saves <see cref="WorkItem"/> aggregates. Holds only what the commands need; queries read the database directly.
/// </summary>
public interface IWorkItemRepository
{
    /// <summary>Adds the work item and saves it at once.</summary>
    Task AddAsync(WorkItem workItem, CancellationToken cancellationToken);
}
