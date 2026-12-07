using FastEndpoints;
using FluentValidation;
using FluentValidation.Results;
using WorkItemTracker.SharedKernel.Results;
using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.Features.CreateWorkItem;

/// <summary>
/// Rejects a bad name or an empty assignee before the handler runs. The rules live in the value objects,
/// so this validator and the domain can never disagree. Whether the assignee exists is the handler's job.
/// </summary>
internal sealed class CreateWorkItemRequestValidator : Validator<CreateWorkItemRequest>
{
    public CreateWorkItemRequestValidator()
    {
        RuleFor(request => request.Name).Custom((name, context) =>
            AddFailureIfAny(WorkItemName.Create(name), context));

        RuleFor(request => request.AssigneeId).Custom((assigneeId, context) =>
            AddFailureIfAny(AssigneeId.Create(assigneeId), context));
    }

    private static void AddFailureIfAny<T>(Result<T> result, FluentValidation.ValidationContext<CreateWorkItemRequest> context)
    {
        if (result.IsFailure)
        {
            context.AddFailure(new ValidationFailure(context.PropertyPath, result.Error.Description)
            {
                ErrorCode = result.Error.Code
            });
        }
    }
}
