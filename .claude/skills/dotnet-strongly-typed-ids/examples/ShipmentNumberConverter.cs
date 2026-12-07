using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Shipping.Domain.Shipments;

namespace Shipping.Infrastructure.Database;

public sealed class ShipmentNumberConverter()
    : ValueConverter<ShipmentNumber, string>(number => number.Value, value => ShipmentNumber.FromDatabase(value));
