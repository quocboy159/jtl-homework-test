using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee;
using WorkItemTracker.WorkItems.Features.Shared;

namespace WorkItemTracker.WorkItems.UnitTests.Features;

public sealed class GetWorkItemsByAssigneeQueryHandlerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Alice = Guid.NewGuid();
    private static readonly Guid Bob = Guid.NewGuid();

    private readonly TestDatabase _database = new();
    private readonly FakeUsersModuleApi _usersModuleApi = new(Alice, Bob);

    [Fact]
    public async Task HandleAsync_WithItemsForSeveralUsers_ReturnsOnlyAssigneesItemsOldestFirst()
    {
        // Arrange
        await SaveAsync("Alice second", Alice, Start.AddMinutes(2));
        await SaveAsync("Bob only", Bob, Start.AddMinutes(1));
        await SaveAsync("Alice first", Alice, Start);
        await SaveAsync("Alice third", Alice, Start.AddMinutes(3));

        // Act
        var result = await HandleAsync(Alice);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Select(workItem => workItem.Name).ShouldBe(["Alice first", "Alice second", "Alice third"]);
        result.Value.ShouldAllBe(workItem => workItem.AssigneeId == Alice);
    }

    [Fact]
    public async Task HandleAsync_WithSameCreationTime_OrdersByIdentifier()
    {
        // Arrange
        await SaveAsync("Alice one", Alice, Start);
        await SaveAsync("Alice two", Alice, Start);
        await SaveAsync("Alice three", Alice, Start);

        // Act
        var result = await HandleAsync(Alice);

        // Assert
        var identifiers = result.Value.Select(workItem => workItem.Id).ToList();
        identifiers.ShouldBe(identifiers.Order().ToList());
    }

    [Fact]
    public async Task HandleAsync_ForExistingUserWithoutItems_ReturnsEmptyList()
    {
        // Arrange
        await SaveAsync("Alice first", Alice, Start);

        // Act
        var result = await HandleAsync(Bob);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandleAsync_ForUnknownUser_ReturnsNotFound()
    {
        // Arrange
        var unknownUser = Guid.NewGuid();

        // Act
        var result = await HandleAsync(unknownUser);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("WorkItems.AssigneeNotFound");
        result.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    private async Task<Result<IReadOnlyList<WorkItemResponse>>> HandleAsync(Guid assignee)
    {
        await using var context = _database.CreateContext();
        var handler = new GetWorkItemsByAssigneeQueryHandler(context, _usersModuleApi);

        return await handler.HandleAsync(
            new GetWorkItemsByAssigneeQuery(AssigneeId.Create(assignee).Value),
            CancellationToken.None);
    }

    private async Task SaveAsync(string name, Guid assignee, DateTimeOffset createdAtUtc)
    {
        await using var context = _database.CreateContext();
        context.WorkItems.Add(WorkItem.Create(
            WorkItemName.Create(name).Value,
            AssigneeId.Create(assignee).Value,
            createdAtUtc));
        await context.SaveChangesAsync();
    }
}
