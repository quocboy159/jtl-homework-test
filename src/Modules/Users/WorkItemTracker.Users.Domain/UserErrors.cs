using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.Users.Domain;

/// <summary>
/// Every expected failure of the Users module. Codes are stable and follow "Users.&lt;Name&gt;".
/// </summary>
public static class UserErrors
{
    public static readonly Error UsernameEmpty =
        Error.Validation("Users.UsernameEmpty", "Username must not be empty.");

    public static readonly Error UsernameLength =
        Error.Validation(
            "Users.UsernameLength",
            $"Username must be between {Username.MinLength} and {Username.MaxLength} characters.");

    public static readonly Error UsernameCharacters =
        Error.Validation("Users.UsernameCharacters", "Username may only contain the letters a to z, digits, '.', '_' and '-'.");

    public static readonly Error IdEmpty =
        Error.Validation("Users.IdEmpty", "User identifier must not be empty.");

    public static Error UsernameTaken(Username username) =>
        Error.Conflict("Users.UsernameTaken", $"Username '{username.Value}' is already taken.");

    public static Error NotFound(UserId id) =>
        Error.NotFound("Users.NotFound", $"User '{id}' was not found.");
}
