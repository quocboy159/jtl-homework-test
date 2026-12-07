using Microsoft.EntityFrameworkCore;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.UnitTests.Infrastructure;

public sealed class UserRepositoryTests
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task AddAsync_WithNewUser_SavesUser()
    {
        var user = User.Create(Username.Create("alice").Value);

        await using (var context = _database.CreateContext())
        {
            await new UserRepository(context).AddAsync(user, CancellationToken.None);
        }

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
        await SaveUserAsync("alice");
        await using var context = _database.CreateContext();

        var taken = await new UserRepository(context)
            .IsUsernameTakenAsync(Username.Create(candidate).Value, CancellationToken.None);

        taken.ShouldBeTrue();
    }

    [Fact]
    public async Task IsUsernameTakenAsync_WhenNameIsFree_ReturnsFalse()
    {
        await SaveUserAsync("alice");
        await using var context = _database.CreateContext();

        var taken = await new UserRepository(context)
            .IsUsernameTakenAsync(Username.Create("bob").Value, CancellationToken.None);

        taken.ShouldBeFalse();
    }

    private async Task SaveUserAsync(string username)
    {
        await using var context = _database.CreateContext();
        await new UserRepository(context).AddAsync(User.Create(Username.Create(username).Value), CancellationToken.None);
    }
}
