using Riok.Mapperly.Abstractions;
using Shipments.Domain;
using Shipments.Domain.Contracts;

namespace Shipments.MapperlyVersion;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class ShipmentMapper
{
    public static partial ShipmentResponse ToResponse(this Shipment shipment);

    public static partial IQueryable<ShipmentResponse> ProjectToResponse(this IQueryable<Shipment> query);

    public static partial IQueryable<ShipmentSummaryResponse> ProjectToSummary(this IQueryable<Shipment> query);

    [MapPropertyFromSource(nameof(ShipmentSummaryResponse.TotalQuantity), Use = nameof(TotalQuantity))]
    private static partial ShipmentSummaryResponse ToSummary(Shipment shipment);

    private static int TotalQuantity(Shipment shipment) => shipment.Items.Sum(i => i.Quantity);
}
