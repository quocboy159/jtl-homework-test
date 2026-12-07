using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.UnitTests.Domain;

public sealed class UserTests
{
    [Fact]
    public void Create_WithValidUsername_AssignsNewIdentifierAndUsername()
    {
        var username = Username.Create("alice").Value;

        var user = User.Create(username);

        user.Id.Value.ShouldNotBe(Guid.Empty);
        user.Username.ShouldBe(username);
    }

    [Fact]
    public void Create_CalledTwice_AssignsDifferentIdentifiers()
    {
        var username = Username.Create("alice").Value;

        var first = User.Create(username);
        var second = User.Create(username);

        first.Id.ShouldNotBe(second.Id);
    }
}
