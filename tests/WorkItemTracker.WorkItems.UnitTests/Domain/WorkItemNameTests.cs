using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.UnitTests.Domain;

public sealed class WorkItemNameTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Create_WithNoText_ReturnsNameEmpty(string? value)
    {
        // Act
        var result = WorkItemName.Create(value);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(WorkItemErrors.NameEmpty);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Create_WithLengthAtLimits_Succeeds(int length)
    {
        // Arrange
        var value = new string('a', length);

        // Act
        var result = WorkItemName.Create(value);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
    }

    [Fact]
    public void Create_WithLengthAboveLimit_ReturnsNameTooLong()
    {
        // Arrange
        var value = new string('a', 201);

        // Act
        var result = WorkItemName.Create(value);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(WorkItemErrors.NameTooLong);
    }

    [Fact]
    public void Create_WithSurroundingWhitespace_TrimsBeforeCheckingLength()
    {
        // Arrange
        var value = $"  {new string('a', 200)}  ";

        // Act
        var result = WorkItemName.Create(value);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.Length.ShouldBe(200);
    }
}
