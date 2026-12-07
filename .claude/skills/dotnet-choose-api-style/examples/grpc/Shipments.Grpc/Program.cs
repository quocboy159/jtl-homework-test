using Shipments.Grpc;
using Shipments.Grpc.Tracking;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc(options =>
{
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

builder.Services.AddSingleton<ShipmentStore>();

var app = builder.Build();

app.MapGrpcService<ShipmentTrackingService>();

app.MapPost("/api/shipments/dispatch/{shipmentNumber}", (string shipmentNumber, ShipmentStore store) =>
    store.ChangeStatus(shipmentNumber, ShipmentStatus.Dispatched)
        ? Results.NoContent()
        : Results.NotFound());

app.Run();
