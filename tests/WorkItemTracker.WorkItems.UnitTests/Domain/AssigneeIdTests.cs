using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.UnitTests.Domain;

public sealed class AssigneeIdTests
{
    [Fact]
    public void Create_WithEmptyIdentifier_ReturnsAssigneeEmpty()
    {
        // Act
        var result = AssigneeId.Create(Guid.Empty);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(WorkItemErrors.AssigneeEmpty);
    }

    [Fact]
    public void Create_WithIdentifier_KeepsValue()
    {
        // Arrange
        var value = Guid.NewGuid();

        // Act
        var result = AssigneeId.Create(value);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
    }
}
