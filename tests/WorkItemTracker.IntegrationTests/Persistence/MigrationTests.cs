using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.IntegrationTests.Infrastructure;
using WorkItemTracker.Users.Infrastructure.Persistence;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.IntegrationTests.Persistence;

/// <summary>
/// The database the host's startup migrations build: each module in its own schema (decision record 0002),
/// and migrations that match the model, so no model change ships without its migration.
/// </summary>
public sealed class MigrationTests(WorkItemTrackerFactory factory) : IClassFixture<WorkItemTrackerFactory>
{
    [Fact]
    public async Task Migrate_OnStartup_CreatesTablesOnlyInModuleSchemas()
    {
        // Arrange: reading Services starts the host, which applies both modules' migrations.
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<UsersDbContext>();

        // Act
        var tables = await dbContext.Database
            .SqlQueryRaw<string>(
                """
                SELECT table_schema || '.' || table_name AS "Value"
                FROM information_schema.tables
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
                ORDER BY 1
                """)
            .ToListAsync();

        // Assert
        tables.ShouldBe(
        [
            "users.__EFMigrationsHistory",
            "users.users",
            "work_items.__EFMigrationsHistory",
            "work_items.work_items",
        ]);
    }

    [Theory]
    [InlineData(typeof(UsersDbContext))]
    [InlineData(typeof(WorkItemsDbContext))]
    public async Task Model_ComparedWithSnapshot_HasNoChangesMissingFromMigrations(Type dbContextType)
    {
        // Arrange
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = (DbContext)scope.ServiceProvider.GetRequiredService(dbContextType);
        var snapshotModel = SnapshotModel(dbContext);
        var currentModel = dbContext.GetService<IDesignTimeModel>().Model;

        // Act
        var hasDifferences = dbContext.GetService<IMigrationsModelDiffer>()
            .HasDifferences(snapshotModel.GetRelationalModel(), currentModel.GetRelationalModel());

        // Assert
        hasDifferences.ShouldBeFalse(
            $"{dbContextType.Name} changed without a migration: run dotnet ef migrations add for its Infrastructure project.");
    }

    // The model as the last migration left it, prepared the same way Entity Framework Core prepares a model it runs.
    // These are the steps of Database.HasPendingModelChanges(), which only arrives in Entity Framework Core 9:
    // replace this helper and the differ call with it when the project moves to Entity Framework Core 9 or later.
    private static IModel SnapshotModel(DbContext dbContext)
    {
        var snapshot = dbContext.GetService<IMigrationsAssembly>().ModelSnapshot;
        snapshot.ShouldNotBeNull($"{dbContext.GetType().Name} has no migrations.");

        var model = snapshot.Model is IMutableModel mutableModel ? mutableModel.FinalizeModel() : snapshot.Model;

        return dbContext.GetService<IModelRuntimeInitializer>().Initialize(model);
    }
}
