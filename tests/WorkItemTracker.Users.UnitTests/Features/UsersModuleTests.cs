using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.Users.Features;
using WorkItemTracker.Users.PublicApi;

namespace WorkItemTracker.Users.UnitTests.Features;

public sealed class UsersModuleTests
{
    private const string ConnectionStringKey = "ConnectionStrings:WorkItemTracker";

    [Fact]
    public void AddUsersModule_WithConnectionString_RegistersPublicApi()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateConfiguration("Host=localhost;Database=work_item_tracker");

        // Act
        services.AddUsersModule(configuration);

        // Assert
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetService<IUsersModuleApi>().ShouldNotBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddUsersModule_WithoutConnectionString_ThrowsWithItsName(string? connectionString)
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(connectionString);

        // Act
        var exception = Should.Throw<InvalidOperationException>(() => services.AddUsersModule(configuration));

        // Assert
        exception.Message.ShouldContain(ConnectionStringKey);
    }

    private static IConfiguration CreateConfiguration(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [ConnectionStringKey] = connectionString })
            .Build();
}
