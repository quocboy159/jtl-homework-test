using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.UnitTests.Domain;

public sealed class UserTests
{
    [Fact]
    public void Create_WithValidUsername_AssignsNewIdentifierAndUsername()
    {
        // Arrange
        var username = Username.Create("alice").Value;

        // Act
        var user = User.Create(username);

        // Assert
        user.Id.Value.ShouldNotBe(Guid.Empty);
        user.Username.ShouldBe(username);
    }

    [Fact]
    public void Create_CalledTwice_AssignsDifferentIdentifiers()
    {
        // Arrange
        var username = Username.Create("alice").Value;

        // Act
        var first = User.Create(username);
        var second = User.Create(username);

        // Assert
        first.Id.ShouldNotBe(second.Id);
    }
}
