using Microsoft.EntityFrameworkCore;
using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features.CreateUser;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.Features.GetUserById;

/// <summary>
/// Read side: no repository and no change tracking, only the columns the response needs.
/// </summary>
internal sealed class GetUserByIdQueryHandler(UsersDbContext dbContext) : IQueryHandler<GetUserByIdQuery, UserResponse>
{
    public async Task<Result<UserResponse>> HandleAsync(GetUserByIdQuery query, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == query.UserId)
            .Select(user => new { user.Id, user.Username })
            .SingleOrDefaultAsync(cancellationToken);

        return user is null
            ? UserErrors.NotFound(query.UserId)
            : new UserResponse(user.Id.Value, user.Username.Value);
    }
}
