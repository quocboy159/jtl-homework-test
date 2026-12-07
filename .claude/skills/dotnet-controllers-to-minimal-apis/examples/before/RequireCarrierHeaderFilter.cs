using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Shipments.Api.Before;

public sealed class RequireCarrierHeaderFilter(ILogger<RequireCarrierHeaderFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.Request.Headers.TryGetValue("X-Carrier-Id", out var carrierId))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Missing carrier",
                Detail = "The X-Carrier-Id header is required."
            })
            { StatusCode = StatusCodes.Status400BadRequest };
            return;
        }

        logger.LogInformation("Carrier {CarrierId} calls {Action}", carrierId.ToString(), context.ActionDescriptor.DisplayName);
        await next();
    }
}
