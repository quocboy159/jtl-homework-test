using Microsoft.EntityFrameworkCore;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.Infrastructure.Persistence;

internal sealed class UserRepository(UsersDbContext dbContext) : IUserRepository
{
    public Task<bool> IsUsernameTakenAsync(Username username, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(username);

        return dbContext.Users.AnyAsync(
            user => EF.Property<string>(user, UserConfiguration.NormalizedUsername) == username.NormalizedValue,
            cancellationToken);
    }

    public async Task AddAsync(User user, CancellationToken cancellationToken)
    {
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
