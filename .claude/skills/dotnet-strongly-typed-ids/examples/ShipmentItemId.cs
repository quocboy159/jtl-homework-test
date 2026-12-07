using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Shipping.Domain.Shipments;

public readonly record struct ShipmentItemId(long Value)
    : IStronglyTypedId<ShipmentItemId, long>, IParsable<ShipmentItemId>
{
    public static ShipmentItemId From(long value) => new(value);

    public static ShipmentItemId Parse(string s, IFormatProvider? provider) => new(long.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out ShipmentItemId result)
    {
        if (long.TryParse(s, NumberStyles.Integer, provider, out var value) && value > 0)
        {
            result = new ShipmentItemId(value);
            return true;
        }

        result = default;
        return false;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
