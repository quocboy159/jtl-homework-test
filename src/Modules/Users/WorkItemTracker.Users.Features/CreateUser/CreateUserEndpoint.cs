using FastEndpoints;
using Microsoft.AspNetCore.Http;
using WorkItemTracker.SharedKernel.Endpoints;
using WorkItemTracker.Users.Features.GetUserById;

using CreateUserHandler = WorkItemTracker.SharedKernel.Messaging.ICommandHandler<
    WorkItemTracker.Users.Features.CreateUser.CreateUserCommand,
    WorkItemTracker.Users.Features.CreateUser.UserResponse>;

namespace WorkItemTracker.Users.Features.CreateUser;

internal sealed class CreateUserEndpoint(CreateUserHandler handler)
    : Endpoint<CreateUserRequest, UserResponse>
{
    public override void Configure()
    {
        Post("/users");
        AllowAnonymous();
        Description(builder => builder
            .Produces<UserResponse>(StatusCodes.Status201Created)
            .ProducesProblemDetails(StatusCodes.Status400BadRequest)
            .ProducesProblemDetails(StatusCodes.Status409Conflict));
        Summary(summary => summary.Summary = "Create a user by username.");
    }

    public override async Task HandleAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CreateUserCommand(request.Username), cancellationToken);
        if (result.IsFailure)
        {
            await HttpContext.SendFailureAsync(result.Error, cancellationToken);
            return;
        }

        await Send.CreatedAtAsync<GetUserByIdEndpoint>(
            new { id = result.Value.Id },
            result.Value,
            cancellation: cancellationToken);
    }
}
