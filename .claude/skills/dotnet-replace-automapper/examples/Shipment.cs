namespace Shipments.Domain;

public enum ShipmentStatus
{
    Created,
    Processing,
    Dispatched,
    InTransit,
    Delivered,
    Cancelled
}

public class Address
{
    public required string Street { get; set; }
    public required string City { get; set; }
    public required string Zip { get; set; }
}

public class Shipment
{
    public Guid Id { get; set; }
    public required string Number { get; set; }
    public required string OrderId { get; set; }
    public required Address Address { get; set; }
    public required string Carrier { get; set; }
    public required string ReceiverEmail { get; set; }
    public required ShipmentStatus Status { get; set; }
    public required List<ShipmentItem> Items { get; set; } = [];
    public required DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public static Shipment Create(string number, string orderId, Address address, string carrier,
        string receiverEmail, IEnumerable<(string Product, int Quantity)> items, DateTime now)
        => new()
        {
            Number = number,
            OrderId = orderId,
            Address = address,
            Carrier = carrier,
            ReceiverEmail = receiverEmail,
            Status = ShipmentStatus.Created,
            Items = items.Select(x => new ShipmentItem { Product = x.Product, Quantity = x.Quantity }).ToList(),
            CreatedAt = now
        };

    public bool TryChangeAddress(Address address, DateTime now)
    {
        if (Status is not (ShipmentStatus.Created or ShipmentStatus.Processing))
        {
            return false;
        }

        Address = address;
        UpdatedAt = now;
        return true;
    }
}

public class ShipmentItem
{
    public long Id { get; set; }
    public required string Product { get; set; }
    public required int Quantity { get; set; }
    public Guid ShipmentId { get; set; }
    public Shipment Shipment { get; set; } = null!;
}
