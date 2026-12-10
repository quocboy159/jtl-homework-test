using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WorkItemTracker.WorkItems.Infrastructure.Persistence;

/// <summary>
/// Lets <c>dotnet ef migrations add</c> build the context from this project alone, so the host needs no
/// design package. Creating a migration never connects, so the connection string only names the provider's target.
/// </summary>
internal sealed class WorkItemsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<WorkItemsDbContext>
{
    public WorkItemsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<WorkItemsDbContext>();
        WorkItemsInfrastructureExtensions.UsePostgreSql(options, "Host=localhost;Database=work_item_tracker");

        return new WorkItemsDbContext(options.Options);
    }
}
