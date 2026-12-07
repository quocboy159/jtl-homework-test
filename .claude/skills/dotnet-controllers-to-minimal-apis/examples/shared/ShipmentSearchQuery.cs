namespace Shipments.Api.Shared;

public sealed record ShipmentSearchQuery(string? Carrier, ShipmentStatus? Status, int Page = 1, int PageSize = 20);
