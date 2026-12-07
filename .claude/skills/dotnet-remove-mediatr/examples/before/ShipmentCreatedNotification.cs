using MediatR;
using Microsoft.Extensions.Logging;
using Modules.Carriers.PublicApi;
using Modules.Carriers.PublicApi.Contracts;
using Modules.Shipments.Domain.Entities;
using Modules.Stocks.PublicApi;
using Modules.Stocks.PublicApi.Contracts;

namespace Modules.Shipments.Features.Notifications;

internal sealed record ShipmentCreatedNotification(Shipment Shipment) : INotification;

internal sealed class CreateCarrierShipmentOnShipmentCreated(ICarrierModuleApi carrierApi)
    : INotificationHandler<ShipmentCreatedNotification>
{
    public Task Handle(ShipmentCreatedNotification notification, CancellationToken cancellationToken)
    {
        var shipment = notification.Shipment;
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
    : INotificationHandler<ShipmentCreatedNotification>
{
    public async Task Handle(ShipmentCreatedNotification notification, CancellationToken cancellationToken)
    {
        var request = new UpdateStockRequest(
            notification.Shipment.Items.Select(x => new ProductStock(x.Product, x.Quantity)).ToList(),
            StockOperation.Decrease);

        var response = await stockApi.UpdateStockAsync(request, cancellationToken);
        if (!response.IsSuccess)
        {
            logger.LogError("Stock update failed for order {OrderId}: {Error}", notification.Shipment.OrderId, response.ErrorMessage);
            throw new InvalidOperationException($"Stock update failed: {response.ErrorMessage}");
        }
    }
}
