using FastEndpoints;
using FluentValidation;
using FluentValidation.Results;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.Features.CreateUser;

/// <summary>
/// Rejects a bad username before the handler runs. The rules themselves live in <see cref="Username"/>,
/// so this validator and the domain can never disagree.
/// </summary>
internal sealed class CreateUserRequestValidator : Validator<CreateUserRequest>
{
    public CreateUserRequestValidator() =>
        RuleFor(request => request.Username).Custom((username, context) =>
        {
            var result = Username.Create(username);
            if (result.IsFailure)
            {
                context.AddFailure(new ValidationFailure(context.PropertyPath, result.Error.Description)
                {
                    ErrorCode = result.Error.Code
                });
            }
        });
}
