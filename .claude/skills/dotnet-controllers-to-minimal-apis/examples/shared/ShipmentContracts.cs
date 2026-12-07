using System.ComponentModel.DataAnnotations;

namespace Shipments.Api.Shared;

public enum ShipmentStatus { Created, Dispatched, Delivered, Cancelled }

public sealed record CreateShipmentRequest(
    [Required, StringLength(20)] string OrderId,
    [Required] string Carrier,
    [Required, EmailAddress] string ReceiverEmail,
    [Range(0.1, 1000)] decimal WeightKg);

public sealed record CancelShipmentRequest(string Reason);

public sealed record ShipmentResponse(
    string Number, string OrderId, string Carrier, string ReceiverEmail, decimal WeightKg, ShipmentStatus Status);

public sealed record TrackingResponse(string Number, ShipmentStatus Status);

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
