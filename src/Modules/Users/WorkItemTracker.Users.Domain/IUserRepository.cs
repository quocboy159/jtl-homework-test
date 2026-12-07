namespace WorkItemTracker.Users.Domain;

/// <summary>
/// Saves <see cref="User"/> aggregates. Holds only what the commands need; queries read the database directly.
/// </summary>
public interface IUserRepository
{
    Task<bool> IsUsernameTakenAsync(Username username, CancellationToken cancellationToken);

    /// <summary>Adds the user and saves it at once.</summary>
    Task AddAsync(User user, CancellationToken cancellationToken);
}
