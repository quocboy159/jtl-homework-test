using Shipping.Domain.Carriers;

namespace Shipping.Domain.Shipments;

public sealed class Shipment
{
    private readonly List<ShipmentItem> _items = [];

    public ShipmentId Id { get; private set; }

    public ShipmentNumber Number { get; private set; }

    public CarrierId CarrierId { get; private set; }

    public CarrierId? BackupCarrierId { get; private set; }

    public Address Address { get; private set; } = null!;

    public Address? ReturnAddress { get; private set; }

    public IReadOnlyList<ShipmentItem> Items => _items.AsReadOnly();

    public DateTime CreatedAt { get; private set; }

    private Shipment()
    {
    }

    public static Shipment Create(
        ShipmentNumber number,
        CarrierId carrierId,
        Address address,
        Address? returnAddress,
        IEnumerable<ShipmentItem> items)
    {
        var shipment = new Shipment
        {
            Id = ShipmentId.New(),
            Number = number,
            CarrierId = carrierId,
            Address = address,
            ReturnAddress = returnAddress,
            CreatedAt = DateTime.UtcNow
        };

        shipment._items.AddRange(items);
        return shipment;
    }

    public void AssignBackupCarrier(CarrierId carrierId) => BackupCarrierId = carrierId;
}
