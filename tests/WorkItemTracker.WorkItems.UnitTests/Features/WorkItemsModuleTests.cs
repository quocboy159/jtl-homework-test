using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkItemTracker.WorkItems.Domain;
using WorkItemTracker.WorkItems.Features;

namespace WorkItemTracker.WorkItems.UnitTests.Features;

public sealed class WorkItemsModuleTests
{
    private const string ConnectionStringKey = "ConnectionStrings:WorkItemTracker";

    [Fact]
    public void AddWorkItemsModule_WithConnectionString_RegistersRepository()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateConfiguration("Host=localhost;Database=work_item_tracker");

        // Act
        services.AddWorkItemsModule(configuration);

        // Assert
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetService<IWorkItemRepository>().ShouldNotBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddWorkItemsModule_WithoutConnectionString_ThrowsWithItsName(string? connectionString)
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(connectionString);

        // Act
        var exception = Should.Throw<InvalidOperationException>(() => services.AddWorkItemsModule(configuration));

        // Assert
        exception.Message.ShouldContain(ConnectionStringKey);
    }

    private static IConfiguration CreateConfiguration(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [ConnectionStringKey] = connectionString })
            .Build();
}
