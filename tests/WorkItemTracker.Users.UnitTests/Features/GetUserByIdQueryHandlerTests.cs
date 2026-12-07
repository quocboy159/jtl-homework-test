using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features.GetUserById;

namespace WorkItemTracker.Users.UnitTests.Features;

public sealed class GetUserByIdQueryHandlerTests
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task HandleAsync_WhenUserExists_ReturnsUser()
    {
        // Arrange
        var user = await SaveUserAsync("alice");
        await using var context = _database.CreateContext();
        var handler = new GetUserByIdQueryHandler(context);

        // Act
        var result = await handler.HandleAsync(new GetUserByIdQuery(user.Id), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(user.Id.Value);
        result.Value.Username.ShouldBe("alice");
    }

    [Fact]
    public async Task HandleAsync_WhenUserDoesNotExist_ReturnsNotFound()
    {
        // Arrange
        await SaveUserAsync("alice");
        await using var context = _database.CreateContext();
        var handler = new GetUserByIdQueryHandler(context);

        // Act
        var result = await handler.HandleAsync(new GetUserByIdQuery(UserId.New()), CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Users.NotFound");
        result.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    private async Task<User> SaveUserAsync(string username)
    {
        var user = User.Create(Username.Create(username).Value);
        await using var context = _database.CreateContext();
        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user;
    }
}
