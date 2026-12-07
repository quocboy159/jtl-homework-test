using Microsoft.Extensions.Logging;
using Modules.Carriers.PublicApi;
using Modules.Carriers.PublicApi.Contracts;
using Modules.Common.Features.Events;
using Modules.Shipments.Domain.Entities;
using Modules.Stocks.PublicApi;
using Modules.Stocks.PublicApi.Contracts;

namespace Modules.Shipments.Features.Events;

internal sealed record ShipmentCreatedEvent(Shipment Shipment) : IEvent;

internal sealed class CreateCarrierShipmentOnShipmentCreated(ICarrierModuleApi carrierApi)
    : IEventHandler<ShipmentCreatedEvent>
{
    public Task HandleAsync(ShipmentCreatedEvent @event, CancellationToken cancellationToken)
    {
        var shipment = @event.Shipment;
        var request = new CreateCarrierShipmentRequest(
            shipment.OrderId,
            new Address(shipment.Address.Street, shipment.Address.City, shipment.Address.Zip),
            shipment.Carrier,
            shipment.ReceiverEmail,
            shipment.Items.Select(x => new CarrierShipmentItem(x.Product, x.Quantity)).ToList());

        return carrierApi.CreateShipmentAsync(request, cancellationToken);
    }
}

internal sealed class DecreaseStockOnShipmentCreated(IStockModuleApi stockApi, ILogger<DecreaseStockOnShipmentCreated> logger)
    : IEventHandler<ShipmentCreatedEvent>
{
    public async Task HandleAsync(ShipmentCreatedEvent @event, CancellationToken cancellationToken)
    {
        var request = new UpdateStockRequest(
            @event.Shipment.Items.Select(x => new ProductStock(x.Product, x.Quantity)).ToList(),
            StockOperation.Decrease);

        var response = await stockApi.UpdateStockAsync(request, cancellationToken);
        if (!response.IsSuccess)
        {
            logger.LogError("Stock update failed for order {OrderId}: {Error}", @event.Shipment.OrderId, response.ErrorMessage);
            throw new InvalidOperationException($"Stock update failed: {response.ErrorMessage}");
        }
    }
}
