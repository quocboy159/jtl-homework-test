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
        var result = WorkItemName.Create(value);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(WorkItemErrors.NameEmpty);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Create_WithLengthAtLimits_Succeeds(int length)
    {
        var value = new string('a', length);

        var result = WorkItemName.Create(value);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
    }

    [Fact]
    public void Create_WithLengthAboveLimit_ReturnsNameTooLong()
    {
        var result = WorkItemName.Create(new string('a', 201));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(WorkItemErrors.NameTooLong);
    }

    [Fact]
    public void Create_WithSurroundingWhitespace_TrimsBeforeCheckingLength()
    {
        var result = WorkItemName.Create($"  {new string('a', 200)}  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.Length.ShouldBe(200);
    }
}
