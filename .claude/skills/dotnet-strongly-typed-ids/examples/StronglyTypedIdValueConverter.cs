using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Shipping.Domain;

namespace Shipping.Infrastructure.Database;

public sealed class StronglyTypedIdValueConverter<TId, TValue>()
    : ValueConverter<TId, TValue>(id => id.Value, value => Create(value))
    where TId : struct, IStronglyTypedId<TId, TValue>
    where TValue : notnull
{
    private static TId Create(TValue value) => TId.From(value);
}
