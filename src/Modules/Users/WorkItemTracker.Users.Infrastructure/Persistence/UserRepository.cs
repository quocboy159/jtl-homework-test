using Microsoft.EntityFrameworkCore;
using Npgsql;
using WorkItemTracker.SharedKernel.Results;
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

    public async Task<Result<User>> AddAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        dbContext.Users.Add(user);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUsernameUniqueViolation(exception))
        {
            // Another request saved the same username after the handler's check: the index decided.
            dbContext.Entry(user).State = EntityState.Detached;
            return UserErrors.UsernameTaken(user.Username);
        }

        return user;
    }

    // Only this index maps to a business error; any other database failure stays an exception (500).
    private static bool IsUsernameUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: UserConfiguration.NormalizedUsernameUniqueIndex,
        };
}
