using FastEndpoints;
using Microsoft.AspNetCore.Http;
using WorkItemTracker.SharedKernel.Endpoints;
using WorkItemTracker.WorkItems.Features.Shared;

using CreateWorkItemHandler = WorkItemTracker.SharedKernel.Messaging.ICommandHandler<
    WorkItemTracker.WorkItems.Features.CreateWorkItem.CreateWorkItemCommand,
    WorkItemTracker.WorkItems.Features.Shared.WorkItemResponse>;

namespace WorkItemTracker.WorkItems.Features.CreateWorkItem;

internal sealed class CreateWorkItemEndpoint(CreateWorkItemHandler handler)
    : Endpoint<CreateWorkItemRequest, WorkItemResponse>
{
    public override void Configure()
    {
        Post("/work-items");
        AllowAnonymous();
        Description(builder => builder
            .Produces<WorkItemResponse>(StatusCodes.Status201Created)
            .ProducesProblemDetails(StatusCodes.Status400BadRequest)
            .ProducesProblemDetails(StatusCodes.Status404NotFound));
        Summary(summary => summary.Summary = "Create a work item with a name and an assignee.");
    }

    public override async Task HandleAsync(CreateWorkItemRequest request, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new CreateWorkItemCommand(request.Name, request.AssigneeId),
            cancellationToken);
        if (result.IsFailure)
        {
            await HttpContext.SendFailureAsync(result.Error, cancellationToken);
            return;
        }

        // No Location header: the brief has no endpoint that returns a single work item.
        await Send.ResponseAsync(result.Value, StatusCodes.Status201Created, cancellationToken);
    }
}
