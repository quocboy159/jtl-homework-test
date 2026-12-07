using ErrorOr;

namespace Shipping.Domain.Shipments;

public readonly record struct ShipmentNumber
{
    public const int MaxLength = 20;

    public string Value { get; }

    private ShipmentNumber(string value) => Value = value;

    public static ErrorOr<ShipmentNumber> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Error.Validation("ShipmentNumber.Empty", "Shipment number is required");
        }

        var trimmed = value.Trim().ToUpperInvariant();
        if (trimmed.Length > MaxLength)
        {
            return Error.Validation("ShipmentNumber.TooLong", $"Shipment number must be at most {MaxLength} characters");
        }

        if (!trimmed.All(char.IsAsciiLetterOrDigit))
        {
            return Error.Validation("ShipmentNumber.Invalid", "Shipment number may contain only letters and digits");
        }

        return new ShipmentNumber(trimmed);
    }

    public static ShipmentNumber FromDatabase(string value) => new(value);

    public override string ToString() => Value;
}
