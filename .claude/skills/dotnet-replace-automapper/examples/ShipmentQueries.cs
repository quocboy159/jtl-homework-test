using Microsoft.EntityFrameworkCore;
using Shipments.Domain;
using Shipments.Domain.Contracts;

namespace Shipments.After;

public sealed class GetShipmentByNumberHandler(ShipmentsDbContext context)
{
    public Task<ShipmentResponse?> HandleAsync(string number, CancellationToken ct)
        => context.Shipments
            .Where(s => s.Number == number)
            .Select(ShipmentProjections.ToResponse)
            .FirstOrDefaultAsync(ct);
}

public sealed class GetShipmentsHandler(ShipmentsDbContext context)
{
    public Task<List<ShipmentSummaryResponse>> HandleAsync(string city, CancellationToken ct)
        => context.Shipments
            .Where(s => s.Address.City == city)
            .OrderBy(s => s.Number)
            .Select(ShipmentProjections.ToSummary)
            .ToListAsync(ct);
}

public sealed class CreateShipmentHandler(ShipmentsDbContext context, TimeProvider timeProvider)
{
    public async Task<ShipmentResponse> HandleAsync(CreateShipmentRequest request, string number, CancellationToken ct)
    {
        var shipment = Shipment.Create(
            number,
            request.OrderId,
            request.Address.ToAddress(),
            request.Carrier,
            request.ReceiverEmail,
            request.Items.Select(i => (i.Product, i.Quantity)),
            timeProvider.GetUtcNow().UtcDateTime);

        context.Shipments.Add(shipment);
        await context.SaveChangesAsync(ct);

        return shipment.ToResponse();
    }
}
