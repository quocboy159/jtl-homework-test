using Microsoft.EntityFrameworkCore;
using WorkItemTracker.Users.PublicApi;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.WorkItems.UnitTests;

/// <summary>Stands in for the Users module: only the listed users exist. Counts the calls it receives.</summary>
internal sealed class FakeUsersModuleApi(params Guid[] existingUserIds) : IUsersModuleApi
{
    public int Calls { get; private set; }

    public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(existingUserIds.Contains(userId));
    }
}

/// <summary>Creates contexts over a fresh in-memory database, so each test starts with no data.</summary>
internal sealed class TestDatabase
{
    private readonly DbContextOptions<WorkItemsDbContext> _options = new DbContextOptionsBuilder<WorkItemsDbContext>()
        .UseInMemoryDatabase($"work-items-{Guid.NewGuid()}")
        .Options;

    public WorkItemsDbContext CreateContext() => new(_options);
}
