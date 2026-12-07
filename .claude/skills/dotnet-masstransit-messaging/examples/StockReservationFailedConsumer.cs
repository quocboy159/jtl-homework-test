// Shipments service: cancel the shipment when Stocks reports a failed reservation.
// References StockService.PublicApi for the contract; never a copy of the record.
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShipmentService.Domain;
using ShipmentService.Infrastructure;
using StockService.PublicApi;

namespace ShipmentService.Features.Events;

public sealed class StockReservationFailedConsumer(
    ShipmentsDbContext dbContext,
    ILogger<StockReservationFailedConsumer> logger)
    : IConsumer<StockReservationFailedEvent>
{
    public async Task Consume(ConsumeContext<StockReservationFailedEvent> context)
    {
        var message = context.Message;
        var cancellationToken = context.CancellationToken;

        var shipment = await dbContext.Shipments.FirstOrDefaultAsync(x => x.OrderId == message.OrderId, cancellationToken);

        // Every "nothing to do" case returns normally (ack). Throwing would retry a message
        // that can never succeed and park it in _error.
        if (shipment is null)
        {
            logger.LogWarning("No shipment for order '{OrderId}', ignoring stock reservation failure", message.OrderId);
            return;
        }

        if (shipment.Status == ShipmentStatus.Cancelled)
        {
            logger.LogInformation("Shipment {ShipmentNumber} for order '{OrderId}' is already cancelled",
                shipment.Number, message.OrderId);
            return;
        }

        // The domain method owns the state rule; the consumer never sets Status directly.
        if (!shipment.Cancel())
        {
            logger.LogWarning("Shipment {ShipmentNumber} for order '{OrderId}' is {Status} and can't be cancelled",
                shipment.Number, message.OrderId, shipment.Status);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Cancelled shipment {ShipmentNumber} for order '{OrderId}': {ErrorCodes}",
            shipment.Number, message.OrderId, message.Failures.Select(x => x.ErrorCode));
    }
}
