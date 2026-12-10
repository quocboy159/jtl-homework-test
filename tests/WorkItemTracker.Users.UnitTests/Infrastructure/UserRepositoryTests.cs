using Microsoft.EntityFrameworkCore;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.UnitTests.Infrastructure;

public sealed class UserRepositoryTests
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task AddAsync_WithNewUser_SavesUser()
    {
        // Arrange
        var user = User.Create(Username.Create("alice").Value);

        // Act
        Result<User> result;
        await using (var context = _database.CreateContext())
        {
            result = await new UserRepository(context).AddAsync(user, CancellationToken.None);
        }

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(user.Id);
        await using var readContext = _database.CreateContext();
        var saved = await readContext.Users.SingleAsync();
        saved.Id.ShouldBe(user.Id);
        saved.Username.Value.ShouldBe("alice");
    }

    [Theory]
    [InlineData("alice")]
    [InlineData("ALICE")]
    [InlineData("Alice")]
    public async Task IsUsernameTakenAsync_WhenSameNameExistsInAnyCase_ReturnsTrue(string candidate)
    {
        // Arrange
        await SaveUserAsync("alice");
        await using var context = _database.CreateContext();
        var repository = new UserRepository(context);

        // Act
        var taken = await repository.IsUsernameTakenAsync(Username.Create(candidate).Value, CancellationToken.None);

        // Assert
        taken.ShouldBeTrue();
    }

    [Fact]
    public async Task IsUsernameTakenAsync_WhenNameIsFree_ReturnsFalse()
    {
        // Arrange
        await SaveUserAsync("alice");
        await using var context = _database.CreateContext();
        var repository = new UserRepository(context);

        // Act
        var taken = await repository.IsUsernameTakenAsync(Username.Create("bob").Value, CancellationToken.None);

        // Assert
        taken.ShouldBeFalse();
    }

    private async Task SaveUserAsync(string username)
    {
        await using var context = _database.CreateContext();
        await new UserRepository(context).AddAsync(User.Create(Username.Create(username).Value), CancellationToken.None);
    }
}
