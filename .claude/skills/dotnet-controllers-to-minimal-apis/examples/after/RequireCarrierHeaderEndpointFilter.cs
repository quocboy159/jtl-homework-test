namespace Shipments.Api.After;

public sealed class RequireCarrierHeaderEndpointFilter(ILogger<RequireCarrierHeaderEndpointFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        if (!httpContext.Request.Headers.TryGetValue("X-Carrier-Id", out var carrierId))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Missing carrier",
                detail: "The X-Carrier-Id header is required.");
        }

        logger.LogInformation("Carrier {CarrierId} calls {Endpoint}", carrierId.ToString(), httpContext.GetEndpoint()?.DisplayName);
        return await next(context);
    }
}
