namespace WorkItemTracker.Users.PublicApi;

/// <summary>
/// The only way other modules may ask the Users module anything. It uses plain types (<see cref="Guid"/>),
/// so callers never depend on the Users domain.
/// </summary>
public interface IUsersModuleApi
{
    Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken);
}
