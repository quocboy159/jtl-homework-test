using FastEndpoints;
using FluentValidation;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.Features.GetUserById;

/// <summary>
/// A malformed identifier is already rejected by route binding; this rejects the empty identifier.
/// </summary>
internal sealed class GetUserByIdRequestValidator : Validator<GetUserByIdRequest>
{
    public GetUserByIdRequestValidator() =>
        RuleFor(request => request.Id)
            .NotEmpty()
            .WithErrorCode(UserErrors.IdEmpty.Code)
            .WithMessage(UserErrors.IdEmpty.Description);
}
