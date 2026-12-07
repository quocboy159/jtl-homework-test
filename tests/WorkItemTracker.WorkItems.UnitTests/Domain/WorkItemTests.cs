using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.UnitTests.Domain;

public sealed class WorkItemTests
{
    private static readonly WorkItemName Name = WorkItemName.Create("Write the report").Value;
    private static readonly AssigneeId Assignee = AssigneeId.Create(Guid.NewGuid()).Value;

    [Fact]
    public void Create_WithValidParts_SetsEveryValue()
    {
        // Arrange
        var createdAt = new DateTimeOffset(2026, 12, 7, 9, 30, 0, TimeSpan.Zero);

        // Act
        var workItem = WorkItem.Create(Name, Assignee, createdAt);

        // Assert
        workItem.Id.Value.ShouldNotBe(Guid.Empty);
        workItem.Name.ShouldBe(Name);
        workItem.AssigneeId.ShouldBe(Assignee);
        workItem.CreatedAtUtc.ShouldBe(createdAt);
    }

    [Fact]
    public void Create_WithLocalTime_StoresUniversalTime()
    {
        // Arrange
        var localTime = new DateTimeOffset(2026, 12, 7, 11, 30, 0, TimeSpan.FromHours(2));

        // Act
        var workItem = WorkItem.Create(Name, Assignee, localTime);

        // Assert
        workItem.CreatedAtUtc.Offset.ShouldBe(TimeSpan.Zero);
        workItem.CreatedAtUtc.ShouldBe(localTime);
    }

    [Fact]
    public void Create_WithDefaultAssignee_Throws()
    {
        // Arrange
        var createdAt = new DateTimeOffset(2026, 12, 7, 9, 30, 0, TimeSpan.Zero);

        // Act
        var create = () => WorkItem.Create(Name, default, createdAt);

        // Assert
        Should.Throw<ArgumentException>(create);
    }
}
