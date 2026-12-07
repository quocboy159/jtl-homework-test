using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features.PublicApi;

namespace WorkItemTracker.Users.UnitTests.Features;

public sealed class UsersModuleApiTests
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task UserExistsAsync_WhenUserExists_ReturnsTrue()
    {
        // Arrange
        var user = User.Create(Username.Create("alice").Value);
        await using (var context = _database.CreateContext())
        {
            context.Users.Add(user);
            await context.SaveChangesAsync();
        }

        await using var readContext = _database.CreateContext();
        var api = new UsersModuleApi(readContext);

        // Act
        var exists = await api.UserExistsAsync(user.Id.Value, CancellationToken.None);

        // Assert
        exists.ShouldBeTrue();
    }

    [Fact]
    public async Task UserExistsAsync_WhenUserDoesNotExist_ReturnsFalse()
    {
        // Arrange
        await using var context = _database.CreateContext();
        var api = new UsersModuleApi(context);

        // Act
        var exists = await api.UserExistsAsync(Guid.NewGuid(), CancellationToken.None);

        // Assert
        exists.ShouldBeFalse();
    }
}
