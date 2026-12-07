using WorkItemTracker.SharedKernel.Messaging;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.Users.PublicApi;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features.Shared;

namespace WorkItemTracker.WorkItems.Features.CreateWorkItem;

internal sealed class CreateWorkItemCommandHandler(
    IWorkItemRepository workItemRepository,
    IUsersModuleApi usersModuleApi,
    TimeProvider timeProvider)
    : ICommandHandler<CreateWorkItemCommand, WorkItemResponse>
{
    public async Task<Result<WorkItemResponse>> HandleAsync(
        CreateWorkItemCommand command,
        CancellationToken cancellationToken)
    {
        var nameResult = WorkItemName.Create(command.Name);
        if (nameResult.IsFailure)
        {
            return nameResult.Error;
        }

        var assigneeResult = AssigneeId.Create(command.AssigneeId);
        if (assigneeResult.IsFailure)
        {
            return assigneeResult.Error;
        }

        // The assignee lives in another module, so the aggregate cannot check it alone (docs/adr/0001).
        if (!await usersModuleApi.UserExistsAsync(command.AssigneeId, cancellationToken))
        {
            return WorkItemErrors.AssigneeNotFound(command.AssigneeId);
        }

        var workItem = WorkItem.Create(nameResult.Value, assigneeResult.Value, timeProvider.GetUtcNow());
        await workItemRepository.AddAsync(workItem, cancellationToken);

        return new WorkItemResponse(
            workItem.Id.Value,
            workItem.Name.Value,
            workItem.AssigneeId.Value,
            workItem.CreatedAtUtc);
    }
}
