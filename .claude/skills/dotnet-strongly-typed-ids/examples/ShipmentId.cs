using System.Diagnostics.CodeAnalysis;

namespace Shipping.Domain.Shipments;

public readonly record struct ShipmentId(Guid Value)
    : IStronglyTypedId<ShipmentId, Guid>, IParsable<ShipmentId>
{
    public static ShipmentId New() => new(Guid.CreateVersion7());

    public static ShipmentId Empty => default;

    public static ShipmentId From(Guid value) => new(value);

    public static ShipmentId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out ShipmentId result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = new ShipmentId(value);
            return true;
        }

        result = Empty;
        return false;
    }

    public override string ToString() => Value.ToString();
}
