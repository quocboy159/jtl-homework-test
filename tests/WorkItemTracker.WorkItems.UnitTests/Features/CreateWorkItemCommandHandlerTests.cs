using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features.CreateWorkItem;
using WorkItemTracker.WorkItems.Features.Shared;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.WorkItems.UnitTests.Features;

public sealed class CreateWorkItemCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 30, 0, TimeSpan.Zero);
    private static readonly Guid ExistingUser = Guid.NewGuid();

    private readonly TestDatabase _database = new();
    private readonly FakeUsersModuleApi _usersModuleApi = new(ExistingUser);

    [Fact]
    public async Task HandleAsync_ForExistingAssignee_SavesWorkItemWithClockTime()
    {
        // Arrange
        var command = new CreateWorkItemCommand("  Write the report  ", ExistingUser);

        // Act
        var result = await HandleAsync(command);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Write the report");
        result.Value.AssigneeId.ShouldBe(ExistingUser);
        result.Value.CreatedAtUtc.ShouldBe(Now);
        await using var context = _database.CreateContext();
        var saved = await context.WorkItems.SingleAsync();
        saved.Id.Value.ShouldBe(result.Value.Id);
        saved.Name.Value.ShouldBe("Write the report");
        saved.AssigneeId.Value.ShouldBe(ExistingUser);
        saved.CreatedAtUtc.ShouldBe(Now);
    }

    [Fact]
    public async Task HandleAsync_ForUnknownAssignee_ReturnsNotFoundAndSavesNothing()
    {
        // Arrange
        var command = new CreateWorkItemCommand("Write the report", Guid.NewGuid());

        // Act
        var result = await HandleAsync(command);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("WorkItems.AssigneeNotFound");
        result.Error.Type.ShouldBe(ErrorType.NotFound);
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_WithEmptyName_ReturnsNameEmptyWithoutAskingUsers(string name)
    {
        // Arrange
        var command = new CreateWorkItemCommand(name, ExistingUser);

        // Act
        var result = await HandleAsync(command);

        // Assert
        result.Error.ShouldBe(WorkItemErrors.NameEmpty);
        _usersModuleApi.Calls.ShouldBe(0);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task HandleAsync_WithTooLongName_ReturnsNameTooLong()
    {
        // Arrange
        var command = new CreateWorkItemCommand(new string('a', 201), ExistingUser);

        // Act
        var result = await HandleAsync(command);

        // Assert
        result.Error.ShouldBe(WorkItemErrors.NameTooLong);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task HandleAsync_WithEmptyAssignee_ReturnsAssigneeEmptyWithoutAskingUsers()
    {
        // Arrange
        var command = new CreateWorkItemCommand("Write the report", Guid.Empty);

        // Act
        var result = await HandleAsync(command);

        // Assert
        result.Error.ShouldBe(WorkItemErrors.AssigneeEmpty);
        _usersModuleApi.Calls.ShouldBe(0);
        await AssertNothingSavedAsync();
    }

    private async Task<Result<WorkItemResponse>> HandleAsync(CreateWorkItemCommand command)
    {
        await using var context = _database.CreateContext();
        var handler = new CreateWorkItemCommandHandler(
            new WorkItemRepository(context),
            _usersModuleApi,
            new FakeTimeProvider(Now));

        return await handler.HandleAsync(command, CancellationToken.None);
    }

    private async Task AssertNothingSavedAsync()
    {
        await using var context = _database.CreateContext();
        (await context.WorkItems.CountAsync()).ShouldBe(0);
    }
}
