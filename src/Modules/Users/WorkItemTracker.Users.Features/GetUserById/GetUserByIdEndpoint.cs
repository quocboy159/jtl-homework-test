using FastEndpoints;
using Microsoft.AspNetCore.Http;
using WorkItemTracker.SharedKernel.Endpoints;
using WorkItemTracker.Users.Domain;
using WorkItemTracker.Users.Features.CreateUser;

using GetUserByIdHandler = WorkItemTracker.SharedKernel.Messaging.IQueryHandler<
    WorkItemTracker.Users.Features.GetUserById.GetUserByIdQuery,
    WorkItemTracker.Users.Features.CreateUser.UserResponse>;

namespace WorkItemTracker.Users.Features.GetUserById;

internal sealed class GetUserByIdEndpoint(GetUserByIdHandler handler)
    : Endpoint<GetUserByIdRequest, UserResponse>
{
    public override void Configure()
    {
        Get("/users/{id}");
        AllowAnonymous();
        Description(builder => builder
            .Produces<UserResponse>(StatusCodes.Status200OK)
            .ProducesProblemDetails(StatusCodes.Status400BadRequest)
            .ProducesProblemDetails(StatusCodes.Status404NotFound));
        Summary(summary => summary.Summary = "Get a user by identifier.");
    }

    public override async Task HandleAsync(GetUserByIdRequest request, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetUserByIdQuery(new UserId(request.Id)), cancellationToken);
        if (result.IsFailure)
        {
            await HttpContext.SendFailureAsync(result.Error, cancellationToken);
            return;
        }

        await Send.OkAsync(result.Value, cancellationToken);
    }
}
