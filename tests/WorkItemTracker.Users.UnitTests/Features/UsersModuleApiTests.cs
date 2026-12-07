using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features.PublicApi;

namespace WorkItemTracker.Users.UnitTests.Features;

public sealed class UsersModuleApiTests
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task UserExistsAsync_WhenUserExists_ReturnsTrue()
    {
        var user = User.Create(Username.Create("alice").Value);
        await using (var context = _database.CreateContext())
        {
            context.Users.Add(user);
            await context.SaveChangesAsync();
        }

        await using var readContext = _database.CreateContext();
        var exists = await new UsersModuleApi(readContext).UserExistsAsync(user.Id.Value, CancellationToken.None);

        exists.ShouldBeTrue();
    }

    [Fact]
    public async Task UserExistsAsync_WhenUserDoesNotExist_ReturnsFalse()
    {
        await using var context = _database.CreateContext();

        var exists = await new UsersModuleApi(context).UserExistsAsync(Guid.NewGuid(), CancellationToken.None);

        exists.ShouldBeFalse();
    }
}
