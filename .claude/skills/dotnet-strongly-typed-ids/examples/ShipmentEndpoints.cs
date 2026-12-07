using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Shipping.Domain.Carriers;
using Shipping.Domain.Shipments;
using Shipping.Infrastructure.Database;

namespace Shipping.Features.Shipments;

public sealed record AddressRequest(string Street, string City, string Zip);

public sealed record CreateShipmentRequest(Guid CarrierId, string Number, AddressRequest Address);

public sealed record ShipmentResponse(Guid Id, string Number, Guid CarrierId, string City);

public sealed record ShipmentSummary(ShipmentId Id, CarrierId CarrierId, CarrierId? BackupCarrierId, ShipmentItemId? FirstItemId);

public static class ShipmentEndpoints
{
    public static void MapShipmentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/shipments/{id}", GetById).WithName("GetShipmentById");
        app.MapGet("/api/v2/shipments/{id:guid}", GetById);
        app.MapGet("/api/shipments/{id}/summary", GetSummary).Produces<ShipmentSummary>();
        app.MapGet("/api/shipments", ListByCarrier);
        app.MapPost("/api/shipments", Create);
    }

    private static async Task<IResult> GetById(ShipmentId id, ShippingDbContext dbContext, CancellationToken ct)
    {
        var shipment = await dbContext.Shipments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return shipment is null
            ? Results.NotFound()
            : Results.Ok(shipment.ToResponse());
    }

    private static async Task<IResult> GetSummary(ShipmentId id, ShippingDbContext dbContext, CancellationToken ct)
    {
        var summary = await dbContext.Shipments.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new ShipmentSummary(x.Id, x.CarrierId, x.BackupCarrierId, x.Items.Select(i => (ShipmentItemId?)i.Id).FirstOrDefault()))
            .FirstOrDefaultAsync(ct);
        return summary is null ? Results.NotFound() : Results.Ok(summary);
    }

    private static async Task<IResult> ListByCarrier(CarrierId? carrierId, ShippingDbContext dbContext, CancellationToken ct)
    {
        var query = dbContext.Shipments.AsNoTracking();
        if (carrierId is { } id)
        {
            query = query.Where(x => x.CarrierId == id);
        }

        var shipments = await query.ToListAsync(ct);
        return Results.Ok(shipments.Select(x => x.ToResponse()));
    }

    private static async Task<IResult> Create(CreateShipmentRequest request, ShippingDbContext dbContext, CancellationToken ct)
    {
        var number = ShipmentNumber.Create(request.Number);
        var address = Address.Create(request.Address.Street, request.Address.City, request.Address.Zip);

        List<Error> errors = [.. number.ErrorsOrEmptyList, .. address.ErrorsOrEmptyList];
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }

        var carrierId = new CarrierId(request.CarrierId);
        if (!await dbContext.Carriers.AnyAsync(x => x.Id == carrierId, ct))
        {
            return Results.NotFound();
        }

        var shipment = Shipment.Create(number.Value, carrierId, address.Value, null,
            [ShipmentItem.Create("Keyboard", 1), ShipmentItem.Create("Mouse", 2)]);

        dbContext.Shipments.Add(shipment);
        await dbContext.SaveChangesAsync(ct);

        return Results.CreatedAtRoute("GetShipmentById", new { id = shipment.Id }, shipment.ToResponse());
    }

    private static ShipmentResponse ToResponse(this Shipment shipment) =>
        new(shipment.Id.Value, shipment.Number.Value, shipment.CarrierId.Value, shipment.Address.City);
}
