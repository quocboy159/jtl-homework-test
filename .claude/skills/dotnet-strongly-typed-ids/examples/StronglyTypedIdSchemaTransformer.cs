using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Shipping.Features.Serialization;

public sealed class StronglyTypedIdSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        var valueType = StronglyTypedIdTypes.GetValueType(type);
        if (valueType is null)
        {
            return Task.CompletedTask;
        }

        (schema.Type, schema.Format) = valueType == typeof(Guid) ? (JsonSchemaType.String, "uuid")
            : valueType == typeof(long) ? (JsonSchemaType.Integer, "int64")
            : valueType == typeof(int) ? (JsonSchemaType.Integer, "int32")
            : (JsonSchemaType.String, null);

        schema.Properties?.Clear();
        schema.Required?.Clear();
        return Task.CompletedTask;
    }
}
