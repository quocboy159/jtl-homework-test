using FluentValidation;
using FluentValidation.Results;
using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.SharedKernel.Endpoints;

/// <summary>
/// Lets a request validator report the result of a domain factory such as <c>Username.Create</c>,
/// so each rule is written once, in the domain, and the response carries the domain's error code.
/// </summary>
public static class ValidationContextExtensions
{
    public static void AddFailureIfAny<TRequest>(this ValidationContext<TRequest> context, Result result)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure)
        {
            context.AddFailure(new ValidationFailure(context.PropertyPath, result.Error.Description)
            {
                ErrorCode = result.Error.Code
            });
        }
    }
}
