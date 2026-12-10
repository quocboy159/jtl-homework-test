using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.WorkItems.UnitTests.Infrastructure;

public sealed class WorkItemsDbContextDesignTimeFactoryTests
{
    [Fact]
    public void CreateDbContext_UsesPostgreSqlWithEverythingInWorkItemsSchema()
    {
        // Act
        using var context = new WorkItemsDbContextDesignTimeFactory().CreateDbContext([]);

        // Assert
        context.Database.ProviderName.ShouldBe("Npgsql.EntityFrameworkCore.PostgreSQL");
        context.Model.GetDefaultSchema().ShouldBe("work_items");
        var relationalOptions = RelationalOptionsExtension.Extract(context.GetService<IDbContextOptions>());
        relationalOptions.MigrationsHistoryTableSchema.ShouldBe("work_items");
    }
}
