using Microsoft.Extensions.Logging;
using ShipmentService.PublicApi;
using StockService.Features.Features.DecreaseStock;
using StockService.PublicApi.Contracts;

namespace StockService.Features.Events;

// Wolverine handler: public class, name ends in "Handler", method HandleAsync(message, ct).
// Business failures are logged and the message is acknowledged; only exceptions reach the error policies.
public sealed class ShipmentCreatedHandler(
    IDecreaseStockHandler decreaseStockHandler,
    ILogger<ShipmentCreatedHandler> logger)
{
    public async Task HandleAsync(ShipmentCreatedEvent message, CancellationToken cancellationToken)
    {
        logger.LogInformation("Received shipment created event for order '{OrderId}'", message.OrderId);

        var products = message.Products.Select(x => new ProductStock(x.Product, x.Quantity)).ToList();
        var request = new DecreaseStockRequest(message.OrderId, products);

        var result = await decreaseStockHandler.HandleAsync(request, cancellationToken);
        if (result.IsError)
        {
            logger.LogWarning("Could not decrease stock for order '{OrderId}': {@Errors}", message.OrderId, result.Errors);
        }
    }
}
