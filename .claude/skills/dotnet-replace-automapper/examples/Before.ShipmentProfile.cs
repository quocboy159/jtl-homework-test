using AutoMapper;
using Shipments.Domain;
using Shipments.Domain.Contracts;

namespace Shipments.Before;

public sealed class ShipmentProfile : Profile
{
    public ShipmentProfile()
    {
        CreateMap<Address, AddressResponse>();
        CreateMap<ShipmentItem, ShipmentItemResponse>();
        CreateMap<Shipment, ShipmentResponse>();

        CreateMap<Shipment, ShipmentSummaryResponse>()
            .ForCtorParam(nameof(ShipmentSummaryResponse.TotalQuantity), o => o.MapFrom(s => s.Items.Sum(i => i.Quantity)));

        CreateMap<AddressRequest, Address>();
        CreateMap<ShipmentItemRequest, ShipmentItem>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.ShipmentId, o => o.Ignore())
            .ForMember(d => d.Shipment, o => o.Ignore());
        CreateMap<CreateShipmentRequest, Shipment>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.Number, o => o.Ignore())
            .ForMember(d => d.Status, o => o.MapFrom(_ => ShipmentStatus.Created))
            .ForMember(d => d.CreatedAt, o => o.MapFrom(_ => DateTime.UtcNow))
            .ForMember(d => d.UpdatedAt, o => o.Ignore());
    }
}
