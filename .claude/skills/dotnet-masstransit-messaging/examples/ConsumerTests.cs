// xUnit + Shouldly + Testcontainers (RabbitMQ, PostgreSQL). The test harness runs on the real
// RabbitMQ transport, so topology, queue names and serialization are tested too.
// Every assertion filters by this test's OrderId; every wait has a timeout.
using MassTransit;
using MassTransit.Testing;
using Messaging.Registration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShipmentService.Domain;
using ShipmentService.Features.Events;
using ShipmentService.Infrastructure;
using ShipmentService.PublicApi;
using Shouldly;
using StockService.Domain;
using StockService.Features;
using StockService.Infrastructure;
using StockService.PublicApi;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Messaging.Tests;

public sealed class MessagingFixture : IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3-management").Build();
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    public ServiceProvider Services { get; private set; } = null!;
    public ITestHarness Harness { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_rabbit.StartAsync(), _postgres.StartAsync());

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<StocksDbContext>(o => o.UseNpgsql(Database("stocks")));
        services.AddDbContext<ShipmentsDbContext>(o => o.UseNpgsql(Database("shipments")));
        services.AddScoped<ReserveStockHandler>();

        // Same consumers, endpoint names and retry as production, on the containerized broker.
        services.AddMassTransitTestHarness(bus =>
        {
            bus.SetKebabCaseEndpointNameFormatter();
            bus.AddConsumer<ShipmentCreatedConsumer>().Endpoint(e => e.InstanceId = "stock-service");
            bus.AddConsumer<StockReservationFailedConsumer>().Endpoint(e => e.InstanceId = "shipment-service");
            bus.AddConfigureEndpointsCallback((_, _, endpoint) => endpoint.UseMessageRetry(MessagingRegistration.ConfigureRetry));
            bus.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(new Uri(_rabbit.GetConnectionString()));
                cfg.ConfigureEndpoints(context);
            });
        });

        Services = services.BuildServiceProvider();

        using (var scope = Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<StocksDbContext>().Database.EnsureCreatedAsync();
            await scope.ServiceProvider.GetRequiredService<ShipmentsDbContext>().Database.EnsureCreatedAsync();
        }

        // One harness for the class: its Any() stops waiting after the first idle period,
        // so the tests poll with their own timeout instead.
        Harness = Services.GetRequiredService<ITestHarness>();
        await Harness.Start();
    }

    public async Task DisposeAsync()
    {
        await Harness.Stop();
        await Services.DisposeAsync();
        await Task.WhenAll(_rabbit.DisposeAsync().AsTask(), _postgres.DisposeAsync().AsTask());
    }

    private string Database(string name) => $"{_postgres.GetConnectionString()};Database={name}";
}

public sealed class StockReservationFlowTests(MessagingFixture fixture) : IClassFixture<MessagingFixture>
{
    private readonly string _orderId = $"ORD-{Guid.NewGuid():N}";

    private ITestHarness Harness => fixture.Harness;

    [Fact]
    public async Task Should_publish_stock_reservation_failed_when_stock_is_insufficient()
    {
        var product = "Book-" + _orderId;
        await SeedStockAsync(product, 1);

        await Harness.Bus.Publish(ShipmentCreated(product, 5));

        await WaitUntilAsync(() => Task.FromResult(PublishedFailures().Any()));
        PublishedFailures().Single().Failures.Single().ErrorCode.ShouldBe("Stocks.InsufficientStocks");
        (await GetQuantityAsync(product)).ShouldBe(1);
    }

    [Fact]
    public async Task Should_reserve_once_and_publish_nothing_when_shipment_created_is_delivered_twice()
    {
        var product = "Pen-" + _orderId;
        await SeedStockAsync(product, 10);
        var @event = ShipmentCreated(product, 4);

        await Harness.Bus.Publish(@event);
        await Harness.Bus.Publish(@event);

        await WaitUntilAsync(() => Task.FromResult(
            Harness.Consumed.Select<ShipmentCreatedEvent>(x => x.Context.Message.OrderId == _orderId).Count() == 2));

        (await GetQuantityAsync(product)).ShouldBe(6);
        PublishedFailures().ShouldBeEmpty();
        Harness.Published.Select<Fault<ShipmentCreatedEvent>>(x => x.Context.Message.Message.OrderId == _orderId).ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_cancel_shipment_once_when_failure_event_is_delivered_twice()
    {
        await SeedShipmentAsync(ShipmentStatus.Created);
        var failed = new StockReservationFailedEvent(_orderId, [new StockReservationFailure("Book", "Stocks.ProductNotFound")], DateTime.UtcNow);

        await Harness.Bus.Publish(failed);
        await Harness.Bus.Publish(failed);

        await WaitUntilAsync(() => Task.FromResult(
            Harness.Consumed.Select<StockReservationFailedEvent>(x => x.Context.Message.OrderId == _orderId).Count() == 2));

        (await GetShipmentStatusAsync()).ShouldBe(ShipmentStatus.Cancelled);
        FaultsFor().ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_ack_failure_event_when_order_is_unknown()
    {
        var failed = new StockReservationFailedEvent(_orderId, [new StockReservationFailure("Book", "Stocks.ProductNotFound")], DateTime.UtcNow);

        await Harness.Bus.Publish(failed);

        await WaitUntilAsync(() => Task.FromResult(
            Harness.Consumed.Select<StockReservationFailedEvent>(x => x.Context.Message.OrderId == _orderId).Any()));
        FaultsFor().ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_cancel_shipment_end_to_end_when_product_is_unknown()
    {
        await SeedShipmentAsync(ShipmentStatus.Created);

        await Harness.Bus.Publish(ShipmentCreated("Unknown-" + _orderId, 1));

        await WaitUntilAsync(async () => await GetShipmentStatusAsync() == ShipmentStatus.Cancelled);
        PublishedFailures().Single().Failures.Single().ErrorCode.ShouldBe("Stocks.ProductNotFound");
    }

    private List<StockReservationFailedEvent> PublishedFailures() => Harness.Published
        .Select<StockReservationFailedEvent>(x => x.Context.Message.OrderId == _orderId)
        .Select(x => x.Context.Message)
        .ToList();

    // Fault<T> is published only when retries are exhausted: the real "consumer failed" signal.
    private List<IPublishedMessage<Fault<StockReservationFailedEvent>>> FaultsFor() => Harness.Published
        .Select<Fault<StockReservationFailedEvent>>(x => x.Context.Message.Message.OrderId == _orderId)
        .ToList();

    private ShipmentCreatedEvent ShipmentCreated(string product, int quantity) =>
        new(Guid.NewGuid(), _orderId, "DHL", [new ShipmentProduct(product, quantity)]);

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, int timeoutSeconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Condition was not met in time");
            }

            await Task.Delay(100);
        }
    }

    private async Task SeedStockAsync(string product, int quantity)
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
        db.ProductStocks.Add(new ProductStock { Id = Guid.NewGuid(), ProductName = product, AvailableQuantity = quantity, LastUpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    private async Task<int> GetQuantityAsync(string product)
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
        return await db.ProductStocks.Where(x => x.ProductName == product).Select(x => x.AvailableQuantity).SingleAsync();
    }

    private async Task SeedShipmentAsync(ShipmentStatus status)
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShipmentsDbContext>();
        db.Shipments.Add(new Shipment { Id = Guid.NewGuid(), Number = Guid.NewGuid().ToString("N")[..8], OrderId = _orderId, Status = status });
        await db.SaveChangesAsync();
    }

    private async Task<ShipmentStatus> GetShipmentStatusAsync()
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShipmentsDbContext>();
        return await db.Shipments.Where(x => x.OrderId == _orderId).Select(x => x.Status).SingleAsync();
    }
}
