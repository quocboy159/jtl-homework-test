using ErrorOr;

namespace Shipping.Domain.Shipments;

public sealed record Address
{
    public string Street { get; private init; } = null!;

    public string City { get; private init; } = null!;

    public string Zip { get; private init; } = null!;

    private Address()
    {
    }

    public static ErrorOr<Address> Create(string? street, string? city, string? zip)
    {
        List<Error> errors = [];

        if (string.IsNullOrWhiteSpace(street))
        {
            errors.Add(Error.Validation("Address.Street", "Street is required"));
        }

        if (string.IsNullOrWhiteSpace(city))
        {
            errors.Add(Error.Validation("Address.City", "City is required"));
        }

        if (string.IsNullOrWhiteSpace(zip) || zip.Trim().Length > 10)
        {
            errors.Add(Error.Validation("Address.Zip", "Zip is required and must be at most 10 characters"));
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return new Address { Street = street!.Trim(), City = city!.Trim(), Zip = zip!.Trim() };
    }
}
