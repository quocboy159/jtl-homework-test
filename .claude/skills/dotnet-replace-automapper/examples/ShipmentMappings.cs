using Shipments.Domain;
using Shipments.Domain.Contracts;

namespace Shipments.After;

internal static class ShipmentMappings
{
    public static ShipmentResponse ToResponse(this Shipment shipment)
        => new(
            shipment.Number,
            shipment.OrderId,
            shipment.Address.ToResponse(),
            shipment.Carrier,
            shipment.ReceiverEmail,
            shipment.Status.ToString(),
            shipment.Items.Select(i => i.ToResponse()).ToList());

    public static AddressResponse ToResponse(this Address address)
        => new(address.Street, address.City, address.Zip);

    public static ShipmentItemResponse ToResponse(this ShipmentItem item)
        => new(item.Product, item.Quantity);

    public static Address ToAddress(this AddressRequest request)
        => new() { Street = request.Street, City = request.City, Zip = request.Zip };
}
