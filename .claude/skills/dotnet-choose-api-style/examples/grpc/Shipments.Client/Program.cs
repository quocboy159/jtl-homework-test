using Grpc.Core;
using Shipments.Client;
using Shipments.Grpc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpcClient<ShipmentTracking.ShipmentTrackingClient>(options =>
{
    options.Address = new Uri(builder.Configuration["Services:Shipments:GrpcUrl"]!);
});

builder.Services.AddHostedService<ShipmentStatusWatcher>();

var app = builder.Build();

app.MapGet("/api/tracking/{shipmentNumber}", async (
    string shipmentNumber,
    ShipmentTracking.ShipmentTrackingClient client,
    CancellationToken cancellationToken) =>
{
    try
    {
        var reply = await client.GetShipmentAsync(
            new GetShipmentRequest { Number = shipmentNumber },
            deadline: DateTime.UtcNow.AddSeconds(2),
            cancellationToken: cancellationToken);

        return Results.Ok(new TrackingResponse(
            reply.Number,
            reply.Carrier,
            reply.Status.ToString(),
            reply.UpdatedAt.ToDateTime()));
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
    {
        return Results.NotFound();
    }
});

app.Run();

public sealed record TrackingResponse(string Number, string Carrier, string Status, DateTime UpdatedAt);
