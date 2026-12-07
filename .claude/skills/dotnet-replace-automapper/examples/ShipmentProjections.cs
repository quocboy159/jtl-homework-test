using System.Linq.Expressions;
using Shipments.Domain;
using Shipments.Domain.Contracts;

namespace Shipments.After;

internal static class ShipmentProjections
{
    public static readonly Expression<Func<Shipment, ShipmentResponse>> ToResponse = s => new ShipmentResponse(
        s.Number,
        s.OrderId,
        new AddressResponse(s.Address.Street, s.Address.City, s.Address.Zip),
        s.Carrier,
        s.ReceiverEmail,
        s.Status.ToString(),
        s.Items.Select(i => new ShipmentItemResponse(i.Product, i.Quantity)).ToList());

    public static readonly Expression<Func<Shipment, ShipmentSummaryResponse>> ToSummary = s => new ShipmentSummaryResponse(
        s.Number,
        s.Address.City,
        s.Status.ToString(),
        s.Items.Count,
        s.Items.Sum(i => i.Quantity));
}
