using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.UnitTests.Domain;

public sealed class AssigneeIdTests
{
    [Fact]
    public void Create_WithEmptyIdentifier_ReturnsAssigneeEmpty()
    {
        var result = AssigneeId.Create(Guid.Empty);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(WorkItemErrors.AssigneeEmpty);
    }

    [Fact]
    public void Create_WithIdentifier_KeepsValue()
    {
        var value = Guid.NewGuid();

        var result = AssigneeId.Create(value);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
    }
}
