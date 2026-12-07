using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.Users.Domain;

/// <summary>
/// A username that always satisfies the username rules. It keeps the text as the user typed it
/// (after trimming) and a lowercase form used to compare usernames without regard to letter case.
/// </summary>
public sealed class Username : IEquatable<Username>
{
    public const int MinLength = 3;
    public const int MaxLength = 32;

    private static readonly char[] AllowedSymbols = ['.', '_', '-'];

    private Username(string value)
    {
        Value = value;
        NormalizedValue = value.ToLowerInvariant();
    }

    public string Value { get; }

    public string NormalizedValue { get; }

    public static Result<Username> Create(string? value)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return UserErrors.UsernameEmpty;
        }

        if (trimmed.Length is < MinLength or > MaxLength)
        {
            return UserErrors.UsernameLength;
        }

        if (!trimmed.All(IsAllowedCharacter))
        {
            return UserErrors.UsernameCharacters;
        }

        return new Username(trimmed);
    }

    /// <summary>
    /// Rebuilds a username that was valid when it was saved. Only the persistence layer calls this,
    /// so reading old data never fails because a rule changed later.
    /// </summary>
    internal static Username FromDatabase(string value) => new(value);

    public bool Equals(Username? other) =>
        other is not null && string.Equals(NormalizedValue, other.NormalizedValue, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as Username);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(NormalizedValue);

    public override string ToString() => Value;

    private static bool IsAllowedCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || AllowedSymbols.Contains(character);
}
