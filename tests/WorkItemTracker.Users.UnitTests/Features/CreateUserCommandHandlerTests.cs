using Microsoft.EntityFrameworkCore;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features.CreateUser;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.UnitTests.Features;

public sealed class CreateUserCommandHandlerTests
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task HandleAsync_WithFreeUsername_SavesUserAndReturnsIt()
    {
        // Act
        var result = await HandleAsync("  Alice  ");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Username.ShouldBe("Alice");
        await using var context = _database.CreateContext();
        var saved = await context.Users.SingleAsync();
        saved.Id.Value.ShouldBe(result.Value.Id);
    }

    [Fact]
    public async Task HandleAsync_WithInvalidUsername_ReturnsValidationErrorAndSavesNothing()
    {
        // Act
        var result = await HandleAsync("bad!name");

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.UsernameCharacters);
        result.Error.Type.ShouldBe(ErrorType.Validation);
        await using var context = _database.CreateContext();
        (await context.Users.CountAsync()).ShouldBe(0);
    }

    [Theory]
    [InlineData("alice")]
    [InlineData("ALICE")]
    public async Task HandleAsync_WhenUsernameIsTakenInAnyCase_ReturnsConflict(string secondUsername)
    {
        // Arrange
        await HandleAsync("alice");

        // Act
        var result = await HandleAsync(secondUsername);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Users.UsernameTaken");
        result.Error.Type.ShouldBe(ErrorType.Conflict);
        await using var context = _database.CreateContext();
        (await context.Users.CountAsync()).ShouldBe(1);
    }

    private async Task<Result<UserResponse>> HandleAsync(string username)
    {
        await using var context = _database.CreateContext();
        var handler = new CreateUserCommandHandler(new UserRepository(context));

        return await handler.HandleAsync(new CreateUserCommand(username), CancellationToken.None);
    }
}
