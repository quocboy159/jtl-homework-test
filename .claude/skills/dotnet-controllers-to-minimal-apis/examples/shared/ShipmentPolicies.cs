namespace Shipments.Api.Shared;

public static class ShipmentPolicies
{
    public const string Write = "shipments:write";
    public const string WritesRateLimit = "shipment-writes";
    public const string TrackingCache = "shipment-tracking";
}

public static class ShipmentRouteNames
{
    public const string GetByNumber = "GetShipmentByNumber";
}
