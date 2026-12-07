using FastEndpoints;
using Microsoft.AspNetCore.Http;
using WorkItemTracker.SharedKernel.Endpoints;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features.Shared;

using GetWorkItemsByAssigneeHandler = WorkItemTracker.SharedKernel.Messaging.IQueryHandler<
    WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee.GetWorkItemsByAssigneeQuery,
    System.Collections.Generic.IReadOnlyList<WorkItemTracker.WorkItems.Features.Shared.WorkItemResponse>>;

namespace WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee;

internal sealed class GetWorkItemsByAssigneeEndpoint(GetWorkItemsByAssigneeHandler handler)
    : Endpoint<GetWorkItemsByAssigneeRequest, IReadOnlyList<WorkItemResponse>>
{
    public override void Configure()
    {
        Get("/work-items");
        AllowAnonymous();
        Description(builder => builder
            .Produces<IReadOnlyList<WorkItemResponse>>(StatusCodes.Status200OK)
            .ProducesProblemDetails(StatusCodes.Status400BadRequest)
            .ProducesProblemDetails(StatusCodes.Status404NotFound));
        Summary(summary => summary.Summary = "List the work items assigned to a user, oldest first.");
    }

    public override async Task HandleAsync(GetWorkItemsByAssigneeRequest request, CancellationToken cancellationToken)
    {
        // The validator has already rejected the empty identifier, so this cannot fail.
        var assigneeId = AssigneeId.Create(request.AssigneeId).Value;

        var result = await handler.HandleAsync(new GetWorkItemsByAssigneeQuery(assigneeId), cancellationToken);
        if (result.IsFailure)
        {
            await HttpContext.SendFailureAsync(result.Error, cancellationToken);
            return;
        }

        await Send.OkAsync(result.Value, cancellationToken);
    }
}
