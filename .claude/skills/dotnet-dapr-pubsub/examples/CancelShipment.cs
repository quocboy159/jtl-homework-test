using Dapr;
using Dapr.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shipments.Data;
using Shipments.PublicApi;

namespace Shipments.Features.CancelShipment;

// Publisher side: save first, then publish. No outbox here (out of scope): if the publish fails
// after SaveChanges, the endpoint answers 503 and a repeated request publishes again, because
// cancelling an already cancelled shipment re-sends the event instead of failing.
public static class CancelShipmentEndpoint
{
    public const string Route = "/api/shipments/cancel/{shipmentNumber}";

    public static IEndpointRouteBuilder MapCancelShipment(this IEndpointRouteBuilder app, string updatePolicy)
    {
        app.MapPost(Route, Handle).RequireAuthorization(updatePolicy);
        return app;
    }

    private static async Task<IResult> Handle(
        string shipmentNumber,
        CancelShipmentHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(shipmentNumber, cancellationToken);

        return outcome switch
        {
            CancelShipmentOutcome.Cancelled => Results.NoContent(),
            CancelShipmentOutcome.NotFound => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Shipment not found"),
            CancelShipmentOutcome.NotCancellable => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Shipment can't be cancelled in its current status"),
            CancelShipmentOutcome.EventNotPublished => Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Shipment cancelled, stock update pending. Retry the request"),
            _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError)
        };
    }
}

public enum CancelShipmentOutcome
{
    Cancelled,
    NotFound,
    NotCancellable,
    EventNotPublished
}

public sealed class CancelShipmentHandler(
    ShipmentsDbContext context,
    DaprClient daprClient,
    ILogger<CancelShipmentHandler> logger)
{
    public async Task<CancelShipmentOutcome> HandleAsync(string shipmentNumber, CancellationToken cancellationToken)
    {
        var shipment = await context.Shipments
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Number == shipmentNumber, cancellationToken);

        if (shipment is null)
        {
            return CancelShipmentOutcome.NotFound;
        }

        // Already cancelled: skip the state change but publish again (the subscriber ignores duplicates).
        if (shipment.Status is not ShipmentStatus.Cancelled)
        {
            var cancelResult = shipment.Cancel();
            if (cancelResult.IsError)
            {
                return CancelShipmentOutcome.NotCancellable;
            }

            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Cancelled shipment {ShipmentNumber} for order {OrderId}", shipment.Number, shipment.OrderId);
        }

        var shipmentCancelled = new ShipmentCancelledEvent(
            shipment.Id,
            shipment.Number,
            shipment.OrderId,
            shipment.Items.Select(x => new CancelledProduct(x.Product, x.Quantity)).ToList(),
            shipment.UpdatedAt ?? DateTime.UtcNow);

        try
        {
            await daprClient.PublishEventAsync(
                ShipmentsPubSub.Name,
                ShipmentsPubSub.ShipmentCancelledTopic,
                shipmentCancelled,
                cancellationToken);
        }
        catch (DaprException ex)
        {
            // Sidecar down, component missing or broker unreachable. The cancellation is saved.
            logger.LogError(ex, "Could not publish ShipmentCancelled for shipment {ShipmentNumber}", shipment.Number);
            return CancelShipmentOutcome.EventNotPublished;
        }

        return CancelShipmentOutcome.Cancelled;
    }
}
