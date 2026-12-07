using Google.Protobuf.WellKnownTypes;
using Grpc.Core;

namespace Shipments.Grpc.Tracking;

public sealed class ShipmentTrackingService(ShipmentStore store) : ShipmentTracking.ShipmentTrackingBase
{
    public override Task<ShipmentReply> GetShipment(GetShipmentRequest request, ServerCallContext context)
    {
        var shipment = store.Find(request.Number)
            ?? throw new RpcException(new Status(StatusCode.NotFound, $"Shipment '{request.Number}' was not found"));

        return Task.FromResult(new ShipmentReply
        {
            Number = shipment.Number,
            Carrier = shipment.Carrier,
            Status = shipment.Status,
            UpdatedAt = Timestamp.FromDateTime(shipment.UpdatedAt)
        });
    }

    public override async Task WatchShipmentStatus(
        WatchShipmentStatusRequest request,
        IServerStreamWriter<ShipmentStatusUpdate> responseStream,
        ServerCallContext context)
    {
        if (store.Find(request.Number) is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Shipment '{request.Number}' was not found"));
        }

        await foreach (var shipment in store.WatchAsync(request.Number, context.CancellationToken))
        {
            var update = new ShipmentStatusUpdate
            {
                Number = shipment.Number,
                Status = shipment.Status,
                ChangedAt = Timestamp.FromDateTime(shipment.UpdatedAt)
            };

            await responseStream.WriteAsync(update, context.CancellationToken);
        }
    }
}
