using Microsoft.EntityFrameworkCore;
using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.PublicApi;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features.Shared;
using WorkItemTracker.WorkItems.Infrastructure.Persistence;

namespace WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee;

/// <summary>
/// Read side: no repository and no change tracking. An unknown user gives 404 rather than an empty list,
/// so a client can tell "this user has no work" from "this user does not exist".
/// </summary>
internal sealed class GetWorkItemsByAssigneeQueryHandler(WorkItemsDbContext dbContext, IUsersModuleApi usersModuleApi)
    : IQueryHandler<GetWorkItemsByAssigneeQuery, IReadOnlyList<WorkItemResponse>>
{
    public async Task<Result<IReadOnlyList<WorkItemResponse>>> HandleAsync(
        GetWorkItemsByAssigneeQuery query,
        CancellationToken cancellationToken)
    {
        if (!await usersModuleApi.UserExistsAsync(query.AssigneeId.Value, cancellationToken))
        {
            return WorkItemErrors.AssigneeNotFound(query.AssigneeId.Value);
        }

        var workItems = await dbContext.WorkItems
            .AsNoTracking()
            .Where(workItem => workItem.AssigneeId == query.AssigneeId)
            .OrderBy(workItem => workItem.CreatedAtUtc)
            .ThenBy(workItem => workItem.Id)
            .Select(workItem => new { workItem.Id, workItem.Name, workItem.AssigneeId, workItem.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        return workItems
            .Select(workItem => new WorkItemResponse(
                workItem.Id.Value,
                workItem.Name.Value,
                workItem.AssigneeId.Value,
                workItem.CreatedAtUtc))
            .ToList();
    }
}
