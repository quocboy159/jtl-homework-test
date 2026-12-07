using FastEndpoints;
using FluentValidation;
using FluentValidation.Results;
using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.Features.GetWorkItemsByAssignee;

/// <summary>
/// A malformed identifier is already rejected by binding. A missing one binds as the empty identifier,
/// which <see cref="AssigneeId.Create"/> rejects.
/// </summary>
internal sealed class GetWorkItemsByAssigneeRequestValidator : Validator<GetWorkItemsByAssigneeRequest>
{
    public GetWorkItemsByAssigneeRequestValidator() =>
        RuleFor(request => request.AssigneeId).Custom((assigneeId, context) =>
        {
            var result = AssigneeId.Create(assigneeId);
            if (result.IsFailure)
            {
                context.AddFailure(new ValidationFailure(context.PropertyPath, result.Error.Description)
                {
                    ErrorCode = result.Error.Code
                });
            }
        });
}
