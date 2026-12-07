using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shipping.Domain;

namespace Shipping.Features.Serialization;

public sealed class StronglyTypedIdJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        Nullable.GetUnderlyingType(typeToConvert) is null && StronglyTypedIdTypes.GetValueType(typeToConvert) is not null;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var valueType = StronglyTypedIdTypes.GetValueType(typeToConvert)!;
        var converterType = typeof(StronglyTypedIdJsonConverter<,>).MakeGenericType(typeToConvert, valueType);
        return (JsonConverter)Activator.CreateInstance(converterType)!;
    }
}

public sealed class StronglyTypedIdJsonConverter<TId, TValue> : JsonConverter<TId>
    where TId : struct, IStronglyTypedId<TId, TValue>
    where TValue : notnull, IParsable<TValue>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = JsonSerializer.Deserialize<TValue>(ref reader, options)
            ?? throw new JsonException($"{typeof(TId).Name} cannot be null");
        return TId.From(value);
    }

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value.Value, options);

    public override TId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        return TValue.TryParse(text, CultureInfo.InvariantCulture, out var value)
            ? TId.From(value)
            : throw new JsonException($"'{text}' is not a valid {typeof(TId).Name}");
    }

    public override void WriteAsPropertyName(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
        writer.WritePropertyName(Convert.ToString(value.Value, CultureInfo.InvariantCulture)!);
}

public static class StronglyTypedIdTypes
{
    public static Type? GetValueType(Type type)
    {
        var target = Nullable.GetUnderlyingType(type) ?? type;
        if (!target.IsValueType)
        {
            return null;
        }

        var contract = target.GetInterfaces().FirstOrDefault(i =>
            i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IStronglyTypedId<,>));
        return contract?.GetGenericArguments()[1];
    }
}
