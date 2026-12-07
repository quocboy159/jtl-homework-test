using FastEndpoints;
using FluentValidation;
using WorkItemTracker.SharedKernel.Endpoints;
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
        RuleFor(request => request.Name)
            .Custom((name, context) => context.AddFailureIfAny(WorkItemName.Create(name)));

        RuleFor(request => request.AssigneeId)
            .Custom((assigneeId, context) => context.AddFailureIfAny(AssigneeId.Create(assigneeId)));
    }
}
