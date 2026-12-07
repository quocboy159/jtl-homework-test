using Microsoft.EntityFrameworkCore;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.UnitTests;

/// <summary>
/// Creates contexts over a fresh in-memory database, so each test starts with no data.
/// </summary>
internal sealed class TestDatabase
{
    private readonly DbContextOptions<UsersDbContext> _options = new DbContextOptionsBuilder<UsersDbContext>()
        .UseInMemoryDatabase($"users-{Guid.NewGuid()}")
        .Options;

    public UsersDbContext CreateContext() => new(_options);
}
