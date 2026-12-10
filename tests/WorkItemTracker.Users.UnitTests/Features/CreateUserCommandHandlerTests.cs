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

    [Fact]
    public async Task HandleAsync_WhenSaveFindsUsernameTaken_ReturnsConflict()
    {
        // Arrange
        var handler = new CreateUserCommandHandler(new UsernameTakenOnSaveRepository());

        // Act
        var result = await handler.HandleAsync(new CreateUserCommand("alice"), CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Users.UsernameTaken");
        result.Error.Type.ShouldBe(ErrorType.Conflict);
    }

    private async Task<Result<UserResponse>> HandleAsync(string username)
    {
        await using var context = _database.CreateContext();
        var handler = new CreateUserCommandHandler(new UserRepository(context));

        return await handler.HandleAsync(new CreateUserCommand(username), CancellationToken.None);
    }

    /// <summary>
    /// Two requests at the same moment: the check finds the name free, then the database's unique index rejects it.
    /// </summary>
    private sealed class UsernameTakenOnSaveRepository : IUserRepository
    {
        public Task<bool> IsUsernameTakenAsync(Username username, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<Result<User>> AddAsync(User user, CancellationToken cancellationToken) =>
            Task.FromResult<Result<User>>(UserErrors.UsernameTaken(user.Username));
    }
}
