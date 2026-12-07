namespace Shipments.PublicApi;

// Lives in the publisher's contracts project (the one other services already reference).
// Both services use these constants, so the pubsub name and topic can't drift apart.
public static class ShipmentsPubSub
{
    // Must match metadata.name of the pub/sub component YAML.
    public const string Name = "pubsub";

    public const string ShipmentCancelledTopic = "shipment-cancelled";

    public const string ShipmentCancelledDeadLetterTopic = "shipment-cancelled-dead-letter";
}

// Ids and quantities only: no receiver email, address or other personal data in events.
public sealed record ShipmentCancelledEvent(
    Guid ShipmentId,
    string ShipmentNumber,
    string OrderId,
    List<CancelledProduct> Products,
    DateTime CancelledAt);

public sealed record CancelledProduct(string Product, int Quantity);
