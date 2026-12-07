using FastEndpoints;
using FluentValidation;
using WorkItemTracker.SharedKernel.Endpoints;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.Features.CreateUser;

/// <summary>
/// Rejects a bad username before the handler runs. The rules themselves live in <see cref="Username"/>,
/// so this validator and the domain can never disagree.
/// </summary>
internal sealed class CreateUserRequestValidator : Validator<CreateUserRequest>
{
    public CreateUserRequestValidator() =>
        RuleFor(request => request.Username)
            .Custom((username, context) => context.AddFailureIfAny(Username.Create(username)));
}
