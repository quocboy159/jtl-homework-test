using Microsoft.EntityFrameworkCore;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Infrastructure.Persistence;
using WorkItemTracker.Users.PublicApi;

namespace WorkItemTracker.Users.Features.PublicApi;

/// <summary>
/// The Users module's answer to other modules. Internal, so they can only reach the contract.
/// </summary>
internal sealed class UsersModuleApi(UsersDbContext dbContext) : IUsersModuleApi
{
    public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var id = new UserId(userId);

        return dbContext.Users.AsNoTracking().AnyAsync(user => user.Id == id, cancellationToken);
    }
}
