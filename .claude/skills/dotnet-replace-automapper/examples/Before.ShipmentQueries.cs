using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using Shipments.Domain;
using Shipments.Domain.Contracts;

namespace Shipments.Before;

public sealed class GetShipmentByNumberHandler(ShipmentsDbContext context, IMapper mapper)
{
    public Task<ShipmentResponse?> HandleAsync(string number, CancellationToken ct)
        => context.Shipments
            .Where(s => s.Number == number)
            .ProjectTo<ShipmentResponse>(mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(ct);
}

public sealed class GetShipmentsHandler(ShipmentsDbContext context, IMapper mapper)
{
    public Task<List<ShipmentSummaryResponse>> HandleAsync(string city, CancellationToken ct)
        => context.Shipments
            .Where(s => s.Address.City == city)
            .OrderBy(s => s.Number)
            .ProjectTo<ShipmentSummaryResponse>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
}

public sealed class CreateShipmentHandler(ShipmentsDbContext context, IMapper mapper)
{
    public async Task<ShipmentResponse> HandleAsync(CreateShipmentRequest request, string number, CancellationToken ct)
    {
        var shipment = mapper.Map<Shipment>(request);
        shipment.Number = number;

        context.Shipments.Add(shipment);
        await context.SaveChangesAsync(ct);

        return mapper.Map<ShipmentResponse>(shipment);
    }
}
