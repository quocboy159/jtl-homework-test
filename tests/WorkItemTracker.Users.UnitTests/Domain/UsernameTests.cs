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
        var result = Username.Create(value);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.UsernameEmpty);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("  ab  ")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    public void Create_WithLengthOutsideLimits_ReturnsUsernameLength(string value)
    {
        var result = Username.Create(value);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.UsernameLength);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345")]
    public void Create_WithLengthAtLimits_Succeeds(string value)
    {
        var result = Username.Create(value);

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
        var result = Username.Create(value);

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
        var result = Username.Create(value);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Create_WithSurroundingWhitespace_TrimsWhitespace()
    {
        var result = Username.Create("  Alice  ");

        result.Value.Value.ShouldBe("Alice");
    }

    [Fact]
    public void Create_WithMixedCase_KeepsCaseAndNormalizesToLowercase()
    {
        var username = Username.Create("AliceSmith").Value;

        username.Value.ShouldBe("AliceSmith");
        username.NormalizedValue.ShouldBe("alicesmith");
    }

    [Fact]
    public void Equals_WithSameNameInOtherCase_ReturnsTrue()
    {
        var lower = Username.Create("alice").Value;
        var upper = Username.Create("ALICE").Value;

        lower.ShouldBe(upper);
        lower.GetHashCode().ShouldBe(upper.GetHashCode());
    }
}
