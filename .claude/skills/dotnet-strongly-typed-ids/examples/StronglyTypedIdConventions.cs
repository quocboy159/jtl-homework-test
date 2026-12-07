using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Shipping.Domain;

namespace Shipping.Infrastructure.Database;

public static class StronglyTypedIdConventions
{
    public static ModelConfigurationBuilder AddStronglyTypedIdConversions(
        this ModelConfigurationBuilder configurationBuilder,
        Assembly domainAssembly)
    {
        var idTypes = domainAssembly.GetTypes()
            .Where(type => type is { IsValueType: true, IsGenericTypeDefinition: false })
            .Select(type => (Type: type, Contract: type.GetInterfaces().FirstOrDefault(IsStronglyTypedId)))
            .Where(x => x.Contract is not null);

        foreach (var (idType, contract) in idTypes)
        {
            var valueType = contract!.GetGenericArguments()[1];
            var converterType = typeof(StronglyTypedIdValueConverter<,>).MakeGenericType(idType, valueType);

            configurationBuilder.Properties(idType).HaveConversion(converterType);
        }

        return configurationBuilder;
    }

    private static bool IsStronglyTypedId(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IStronglyTypedId<,>);
}
