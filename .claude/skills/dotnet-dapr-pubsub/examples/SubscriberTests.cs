using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dapr;
using Dapr.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NSubstitute.ClearExtensions;
using Shipments.Data;
using Shipments.Features.CancelShipment;
using Shipments.PublicApi;
using Shouldly;
using Stocks.Data;
using Stocks.Features.RestoreStock;
using Testcontainers.PostgreSql;
using Xunit;

namespace Stocks.Tests.Integration;

// No sidecar in tests: the subscriber is called the way the sidecar calls it (a CloudEvent POST
// with the dapr-api-token header), and DaprClient is replaced with a substitute for publish asserts.
public sealed class DaprPubSubFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AppApiToken = "test-app-api-token";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    public DaprClient DaprClient { get; } = Substitute.For<DaprClient>();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", _postgres.GetConnectionString());
        Environment.SetEnvironmentVariable("APP_API_TOKEN", AppApiToken);   // read by AddDapr() authentication

        // A real fixture applies the migrations of each service here.
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<StocksDbContext>().Database.EnsureCreatedAsync();
        await scope.ServiceProvider.GetRequiredService<ShipmentsDbContext>().GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }

    public new async Task DisposeAsync() => await _postgres.DisposeAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DaprClient>();
            services.AddSingleton(DaprClient);
        });
    }
}

public sealed class SubscriberTests(DaprPubSubFactory factory) : IClassFixture<DaprPubSubFactory>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        factory.DaprClient.ClearReceivedCalls();
        factory.DaprClient.ClearSubstitute();

        using var scope = factory.Services.CreateScope();
        var stocks = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
        await stocks.ProcessedOrders.ExecuteDeleteAsync();
        await stocks.ProductStocks.ExecuteDeleteAsync();
        var shipments = scope.ServiceProvider.GetRequiredService<ShipmentsDbContext>();
        await shipments.Shipments.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Should_list_topic_route_and_dead_letter_topic_for_the_sidecar()
    {
        var client = factory.CreateClient();

        using var subscriptions = JsonDocument.Parse(await client.GetStringAsync("/dapr/subscribe"));

        var subscription = subscriptions.RootElement.EnumerateArray()
            .Single(x => x.GetProperty("topic").GetString() == ShipmentsPubSub.ShipmentCancelledTopic);
        subscription.GetProperty("pubsubName").GetString().ShouldBe(ShipmentsPubSub.Name);
        subscription.GetProperty("route").GetString().ShouldBe("events/shipment-cancelled");
        subscription.GetProperty("deadLetterTopic").GetString().ShouldBe(ShipmentsPubSub.ShipmentCancelledDeadLetterTopic);
    }

    [Fact]
    public async Task Should_restore_stock_when_decreased_order_is_cancelled()
    {
        await SeedAsync(stock: 7, decreasedOrderId: "ORD-1");

        var response = await DeliverAsync(Cancelled("ORD-1", quantity: 3));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadBodyAsync(response)).ShouldBeEmpty();   // empty 2xx = SUCCESS
        (await GetQuantityAsync()).ShouldBe(10);
    }

    [Fact]
    public async Task Should_restore_stock_once_when_event_is_delivered_twice()
    {
        await SeedAsync(stock: 7, decreasedOrderId: "ORD-1");

        (await DeliverAsync(Cancelled("ORD-1", quantity: 3))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var duplicate = await DeliverAsync(Cancelled("ORD-1", quantity: 3));

        duplicate.StatusCode.ShouldBe(HttpStatusCode.OK);   // a duplicate is a success, not a 404 or 409
        (await GetQuantityAsync()).ShouldBe(10);
    }

    [Fact]
    public async Task Should_restore_stock_once_when_deliveries_run_in_parallel()
    {
        await SeedAsync(stock: 7, decreasedOrderId: "ORD-1");

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => DeliverAsync(Cancelled("ORD-1", quantity: 3))));

        responses.ShouldAllBe(x => x.StatusCode == HttpStatusCode.OK);
        (await GetQuantityAsync()).ShouldBe(10);
    }

    [Fact]
    public async Task Should_not_change_stock_when_order_was_never_decreased()
    {
        await SeedAsync(stock: 7, decreasedOrderId: null);

        var response = await DeliverAsync(Cancelled("ORD-2", quantity: 3));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await GetQuantityAsync()).ShouldBe(7);

        using var scope = factory.Services.CreateScope();
        var marker = await scope.ServiceProvider.GetRequiredService<StocksDbContext>().ProcessedOrders.SingleAsync(x => x.OrderId == "ORD-2");
        marker.RestoredAt.ShouldNotBeNull();   // a late decrease for ORD-2 is now skipped
    }

    [Fact]
    public async Task Should_answer_drop_for_an_invalid_event()
    {
        var response = await DeliverAsync(Cancelled("", quantity: 3));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadBodyAsync(response)).ShouldContain("\"DROP\"");
    }

    [Fact]
    public async Task Should_return_401_when_caller_is_not_the_sidecar()
    {
        var response = await DeliverAsync(Cancelled("ORD-1", quantity: 3), token: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Should_publish_shipment_cancelled_after_saving()
    {
        await SeedShipmentAsync("10000001", ShipmentStatus.Created);

        var outcome = await CancelAsync("10000001");

        outcome.ShouldBe(CancelShipmentOutcome.Cancelled);
        await factory.DaprClient.Received(1).PublishEventAsync(
            ShipmentsPubSub.Name,
            ShipmentsPubSub.ShipmentCancelledTopic,
            Arg.Is<ShipmentCancelledEvent>(x => x.OrderId == "ORD-10000001" && x.Products.Single().Quantity == 3),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_keep_cancellation_and_publish_again_when_first_publish_failed()
    {
        await SeedShipmentAsync("10000002", ShipmentStatus.Created);
        factory.DaprClient
            .PublishEventAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ShipmentCancelledEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new DaprException("sidecar unavailable")), Task.CompletedTask);

        (await CancelAsync("10000002")).ShouldBe(CancelShipmentOutcome.EventNotPublished);
        (await CancelAsync("10000002")).ShouldBe(CancelShipmentOutcome.Cancelled);

        await factory.DaprClient.Received(2).PublishEventAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ShipmentCancelledEvent>(), Arg.Any<CancellationToken>());
    }

    private static ShipmentCancelledEvent Cancelled(string orderId, int quantity) =>
        new(Guid.NewGuid(), "10000001", orderId, [new CancelledProduct("Book", quantity)], DateTime.UtcNow);

    // The same envelope the sidecar sends: structured CloudEvent, event in "data".
    private async Task<HttpResponseMessage> DeliverAsync(ShipmentCancelledEvent data, string? token = DaprPubSubFactory.AppApiToken)
    {
        var cloudEvent = new
        {
            specversion = "1.0",
            id = Guid.NewGuid().ToString(),
            source = "shipment-service",
            type = "com.dapr.event.sent",
            topic = ShipmentsPubSub.ShipmentCancelledTopic,
            pubsubname = ShipmentsPubSub.Name,
            datacontenttype = "application/json",
            data
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, RestoreStockSubscriber.Route)
        {
            Content = new StringContent(JsonSerializer.Serialize(cloudEvent, JsonSerializerOptions.Web), Encoding.UTF8, "application/cloudevents+json")
        };
        if (token is not null)
        {
            request.Headers.Add("dapr-api-token", token);
        }

        return await factory.CreateClient().SendAsync(request);
    }

    private static async Task<string> ReadBodyAsync(HttpResponseMessage response) => await response.Content.ReadAsStringAsync();

    private async Task SeedAsync(int stock, string? decreasedOrderId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
        db.ProductStocks.Add(new ProductStock { Id = Guid.NewGuid(), ProductName = "Book", AvailableQuantity = stock, LastUpdatedAt = DateTime.UtcNow });
        if (decreasedOrderId is not null)
        {
            db.ProcessedOrders.Add(new ProcessedOrder { Id = Guid.NewGuid(), OrderId = decreasedOrderId, ProcessedAt = DateTime.UtcNow });
        }

        await db.SaveChangesAsync();
    }

    private async Task<int> GetQuantityAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
        return (await db.ProductStocks.AsNoTracking().SingleAsync(x => x.ProductName == "Book")).AvailableQuantity;
    }

    private async Task SeedShipmentAsync(string number, ShipmentStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShipmentsDbContext>();
        db.Shipments.Add(new Shipment
        {
            Id = Guid.NewGuid(),
            Number = number,
            OrderId = $"ORD-{number}",
            Status = status,
            Items = [new ShipmentItem { Id = Guid.NewGuid(), Product = "Book", Quantity = 3 }]
        });
        await db.SaveChangesAsync();
    }

    private async Task<CancelShipmentOutcome> CancelAsync(string number)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<CancelShipmentHandler>().HandleAsync(number, CancellationToken.None);
    }
}
