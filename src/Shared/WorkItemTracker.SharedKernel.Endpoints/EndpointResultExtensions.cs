using FastEndpoints;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using WorkItemTracker.SharedKernel.Results;

namespace WorkItemTracker.SharedKernel.Endpoints;

/// <summary>
/// Turns a failed <see cref="Result"/> into an error response through the FastEndpoints error pipeline,
/// so domain failures and request validation failures share one Problem Details shape.
/// </summary>
public static class EndpointResultExtensions
{
    private const string GeneralErrorsField = "generalErrors";

    public static Task SendFailureAsync(this HttpContext httpContext, Error error, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>
        {
            new(GeneralErrorsField, error.Description) { ErrorCode = error.Code }
        };

        return httpContext.Response.SendErrorsAsync(failures, ToStatusCode(error.Type), cancellation: cancellationToken);
    }

    public static int ToStatusCode(ErrorType errorType) => errorType switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };
}
