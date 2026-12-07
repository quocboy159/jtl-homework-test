using Microsoft.AspNetCore.Diagnostics;

namespace Shipments.Api.After;

// Turns Minimal API binding failures (malformed JSON, "abc" for an int) into the
// ValidationProblem shape [ApiController] returned, in every environment.
// Needs RouteHandlerOptions.ThrowOnBadRequest = true; otherwise Production writes a bare 400.
public sealed class BadRequestExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
        {
            return false;
        }

        httpContext.Response.StatusCode = badRequest.StatusCode;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new HttpValidationProblemDetails(
                new Dictionary<string, string[]> { ["request"] = [badRequest.Message] })
            {
                Status = badRequest.StatusCode,
                Title = badRequest.StatusCode == StatusCodes.Status400BadRequest
                    ? "One or more validation errors occurred."
                    : null
            }
        });
    }
}
