using Microsoft.EntityFrameworkCore;
using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.Infrastructure.Persistence;

/// <summary>
/// The WorkItems module's own database. No other module uses this context, and it holds no user data
/// beyond the assignee identifier.
/// </summary>
public sealed class WorkItemsDbContext(DbContextOptions<WorkItemsDbContext> options) : DbContext(options)
{
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfiguration(new WorkItemConfiguration());
}
