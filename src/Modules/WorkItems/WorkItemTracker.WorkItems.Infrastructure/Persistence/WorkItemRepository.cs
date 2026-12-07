using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.Infrastructure.Persistence;

internal sealed class WorkItemRepository(WorkItemsDbContext dbContext) : IWorkItemRepository
{
    public async Task AddAsync(WorkItem workItem, CancellationToken cancellationToken)
    {
        dbContext.WorkItems.Add(workItem);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
