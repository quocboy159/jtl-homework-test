using Grpc.Core;
using Shipments.Grpc;

namespace Shipments.Client;

public sealed class ShipmentStatusWatcher(
    ShipmentTracking.ShipmentTrackingClient client,
    ILogger<ShipmentStatusWatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var call = client.WatchShipmentStatus(
                    new WatchShipmentStatusRequest { Number = "10000001" },
                    cancellationToken: stoppingToken);

                await foreach (var update in call.ResponseStream.ReadAllAsync(stoppingToken))
                {
                    logger.LogInformation("Shipment {Number} is now {Status}", update.Number, update.Status);
                }
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled && stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Unavailable)
            {
                logger.LogWarning("Shipments service unavailable, re-subscribing in 5 seconds");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
