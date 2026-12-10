using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.IntegrationTests.Infrastructure;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.IntegrationTests.Persistence;

/// <summary>
/// Behavior only PostgreSQL has: the unique index on the normalized username. The repository is resolved
/// from the running service, so it uses the real provider and the migrated schema.
/// </summary>
public sealed class UserRepositoryTests(WorkItemTrackerFactory factory) : IClassFixture<WorkItemTrackerFactory>
{
    [Fact]
    public async Task AddAsync_WhenNormalizedUsernameExists_ReturnsUsernameTaken()
    {
        // Arrange
        var first = await AddAsync(User.Create(Username.Create("index.alice").Value));

        // Act
        var second = await AddAsync(User.Create(Username.Create("INDEX.Alice").Value));

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsFailure.ShouldBeTrue();
        second.Error.Code.ShouldBe("Users.UsernameTaken");
        second.Error.Description.ShouldBe("Username 'INDEX.Alice' is already taken.");
    }

    // Adds without the handler's check, so only the database index can reject the second user.
    private async Task<Result<User>> AddAsync(User user)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        return await repository.AddAsync(user, CancellationToken.None);
    }
}
