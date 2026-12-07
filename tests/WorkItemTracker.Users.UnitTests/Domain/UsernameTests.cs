using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.UnitTests.Domain;

public sealed class UsernameTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Create_WithNoText_ReturnsUsernameEmpty(string? value)
    {
        // Act
        var result = Username.Create(value);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.UsernameEmpty);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("  ab  ")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    public void Create_WithLengthOutsideLimits_ReturnsUsernameLength(string value)
    {
        // Act
        var result = Username.Create(value);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.UsernameLength);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345")]
    public void Create_WithLengthAtLimits_Succeeds(string value)
    {
        // Act
        var result = Username.Create(value);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
    }

    [Theory]
    [InlineData("alice smith")]
    [InlineData("alice@example")]
    [InlineData("alice!")]
    [InlineData("al/ice")]
    [InlineData("аlice")] // Cyrillic "а", looks like "alice"
    [InlineData("jörg")] // a letter outside a to z
    [InlineData("alice１")] // a full-width digit
    public void Create_WithCharacterNotAllowed_ReturnsUsernameCharacters(string value)
    {
        // Act
        var result = Username.Create(value);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.UsernameCharacters);
    }

    [Theory]
    [InlineData("alice.smith")]
    [InlineData("alice_smith")]
    [InlineData("alice-smith")]
    [InlineData("Alice2026")]
    public void Create_WithAllowedCharacters_Succeeds(string value)
    {
        // Act
        var result = Username.Create(value);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Create_WithSurroundingWhitespace_TrimsWhitespace()
    {
        // Act
        var result = Username.Create("  Alice  ");

        // Assert
        result.Value.Value.ShouldBe("Alice");
    }

    [Fact]
    public void Create_WithMixedCase_KeepsCaseAndNormalizesToLowercase()
    {
        // Act
        var username = Username.Create("AliceSmith").Value;

        // Assert
        username.Value.ShouldBe("AliceSmith");
        username.NormalizedValue.ShouldBe("alicesmith");
    }

    [Fact]
    public void Equals_WithSameNameInOtherCase_ReturnsTrue()
    {
        // Arrange
        var lower = Username.Create("alice").Value;
        var upper = Username.Create("ALICE").Value;

        // Act
        var equal = lower.Equals(upper);

        // Assert
        equal.ShouldBeTrue();
        lower.GetHashCode().ShouldBe(upper.GetHashCode());
    }
}
