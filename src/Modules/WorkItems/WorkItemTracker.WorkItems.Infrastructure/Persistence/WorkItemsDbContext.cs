using Microsoft.EntityFrameworkCore;
using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.Infrastructure.Persistence;

/// <summary>
/// The WorkItems module's own database. No other module uses this context, and it holds no user data
/// beyond the assignee identifier.
/// </summary>
public sealed class WorkItemsDbContext(DbContextOptions<WorkItemsDbContext> options) : DbContext(options)
{
    /// <summary>The database schema that holds every WorkItems table and the WorkItems migration history.</summary>
    public const string Schema = "work_items";

    public DbSet<WorkItem> WorkItems => Set<WorkItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new WorkItemConfiguration());
    }
}
