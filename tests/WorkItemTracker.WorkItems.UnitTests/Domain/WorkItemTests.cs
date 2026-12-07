using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.UnitTests.Domain;

public sealed class WorkItemTests
{
    private static readonly WorkItemName Name = WorkItemName.Create("Write the report").Value;
    private static readonly AssigneeId Assignee = AssigneeId.Create(Guid.NewGuid()).Value;

    [Fact]
    public void Create_WithValidParts_SetsEveryValue()
    {
        var createdAt = new DateTimeOffset(2026, 12, 7, 9, 30, 0, TimeSpan.Zero);

        var workItem = WorkItem.Create(Name, Assignee, createdAt);

        workItem.Id.Value.ShouldNotBe(Guid.Empty);
        workItem.Name.ShouldBe(Name);
        workItem.AssigneeId.ShouldBe(Assignee);
        workItem.CreatedAtUtc.ShouldBe(createdAt);
    }

    [Fact]
    public void Create_WithLocalTime_StoresUniversalTime()
    {
        var localTime = new DateTimeOffset(2026, 12, 7, 11, 30, 0, TimeSpan.FromHours(2));

        var workItem = WorkItem.Create(Name, Assignee, localTime);

        workItem.CreatedAtUtc.Offset.ShouldBe(TimeSpan.Zero);
        workItem.CreatedAtUtc.ShouldBe(localTime);
    }

    [Fact]
    public void Create_WithDefaultAssignee_Throws()
    {
        Should.Throw<ArgumentException>(() => WorkItem.Create(Name, default, DateTimeOffset.UtcNow));
    }
}
