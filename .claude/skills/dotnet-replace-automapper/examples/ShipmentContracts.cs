namespace Shipments.Domain.Contracts;

public sealed record AddressResponse(string Street, string City, string Zip);

public sealed record ShipmentItemResponse(string Product, int Quantity);

public sealed record ShipmentResponse(
    string Number,
    string OrderId,
    AddressResponse Address,
    string Carrier,
    string ReceiverEmail,
    string Status,
    List<ShipmentItemResponse> Items);

public sealed record ShipmentSummaryResponse(
    string Number,
    string AddressCity,
    string Status,
    int ItemsCount,
    int TotalQuantity);

public sealed record AddressRequest(string Street, string City, string Zip);

public sealed record ShipmentItemRequest(string Product, int Quantity);

public sealed record CreateShipmentRequest(
    string OrderId,
    AddressRequest Address,
    string Carrier,
    string ReceiverEmail,
    List<ShipmentItemRequest> Items);
