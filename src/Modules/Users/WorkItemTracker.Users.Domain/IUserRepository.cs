using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.Users.Domain;

/// <summary>
/// Saves <see cref="User"/> aggregates. Holds only what the commands need; queries read the database directly.
/// </summary>
public interface IUserRepository
{
    Task<bool> IsUsernameTakenAsync(Username username, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the user and saves it at once. Returns <see cref="UserErrors.UsernameTaken"/> when the database
    /// already holds the username, which happens when another request saved it after the check.
    /// </summary>
    Task<Result<User>> AddAsync(User user, CancellationToken cancellationToken);
}
