using Common.Domain.Results;
using Microsoft.Extensions.DependencyInjection;
using ShipmentService.PublicApi;
using Shouldly;
using StockService.Features.Features.DecreaseStock;
using StockService.PublicApi.Contracts;
using StockService.Tests.Integration.Configuration;

namespace StockService.Tests.Integration;

// DecreaseStock has no HTTP endpoint; it is driven by the ShipmentCreated event. The business
// paths are covered by driving the handler directly via DI, and the event wiring by publishing
// a ShipmentCreatedEvent through a real MassTransit bus to the Wolverine listener.
public class DecreaseStockTests(StockWebApplicationFactory factory) : BaseTest(factory)
{
    private async Task<Result<Success>> DecreaseAsync(DecreaseStockRequest request)
    {
        using var scope = Factory.Services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<IDecreaseStockHandler>();
        return await handler.HandleAsync(request, CancellationToken.None);
    }

    [Fact]
    public async Task Should_decrease_stock_for_available_product()
    {
        await Factory.SeedProductStockAsync("Book", 10);

        var result = await DecreaseAsync(new DecreaseStockRequest("ORD-1", [new ProductStock("Book", 3)]));

        result.IsError.ShouldBeFalse();
        (await Factory.GetAvailableQuantityAsync("Book")).ShouldBe(7);
    }

    [Fact]
    public async Task Should_not_decrease_stock_twice_when_same_order_is_processed_again()
    {
        await Factory.SeedProductStockAsync("Book", 10);
        var request = new DecreaseStockRequest("ORD-1", [new ProductStock("Book", 3)]);

        (await DecreaseAsync(request)).IsError.ShouldBeFalse();
        var duplicateResult = await DecreaseAsync(request);

        duplicateResult.IsError.ShouldBeFalse();
        (await Factory.GetAvailableQuantityAsync("Book")).ShouldBe(7);
    }

    [Fact]
    public async Task Should_fail_and_not_decrease_when_stock_is_insufficient()
    {
        await Factory.SeedProductStockAsync("Book", 2);

        var result = await DecreaseAsync(new DecreaseStockRequest("ORD-1", [new ProductStock("Book", 5)]));

        result.IsError.ShouldBeTrue();
        (await Factory.GetAvailableQuantityAsync("Book")).ShouldBe(2);
    }

    [Fact]
    public async Task Should_fail_when_product_not_found()
    {
        var result = await DecreaseAsync(new DecreaseStockRequest("ORD-1", [new ProductStock("Unknown", 1)]));

        result.IsError.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_decrease_stock_when_shipment_created_event_is_published()
    {
        await Factory.SeedProductStockAsync("Book", 10);

        var session = await Factory.PublishShipmentCreatedAndWaitAsync(CreateShipmentCreatedEvent("ORD-1", "Book", 4));

        session.Executed.SingleMessage<ShipmentCreatedEvent>().OrderId.ShouldBe("ORD-1");
        (await Factory.GetAvailableQuantityAsync("Book")).ShouldBe(6);
    }

    [Fact]
    public async Task Should_decrease_stock_once_when_shipment_created_event_is_delivered_twice()
    {
        await Factory.SeedProductStockAsync("Book", 10);
        var @event = CreateShipmentCreatedEvent("ORD-1", "Book", 4);

        await Factory.PublishShipmentCreatedAndWaitAsync(@event);
        await Factory.PublishShipmentCreatedAndWaitAsync(@event);

        (await Factory.GetAvailableQuantityAsync("Book")).ShouldBe(6);
    }

    [Fact]
    public async Task Should_acknowledge_without_retry_when_stock_is_insufficient()
    {
        await Factory.SeedProductStockAsync("Book", 2);

        // The tracked session fails the test if the handler throws, so a business failure must not throw
        var session = await Factory.PublishShipmentCreatedAndWaitAsync(CreateShipmentCreatedEvent("ORD-1", "Book", 5));

        session.Executed.MessagesOf<ShipmentCreatedEvent>().Count().ShouldBe(1);
        (await Factory.GetAvailableQuantityAsync("Book")).ShouldBe(2);
    }

    [Fact]
    public async Task Should_move_unreadable_message_to_error_queue()
    {
        var before = await Factory.GetQueueDepthAsync(StockServiceRegistration.ShipmentCreatedErrorQueue);

        await Factory.PublishRawToExchangeAsync(StockServiceRegistration.ShipmentCreatedExchange, "not json");

        await StockWebApplicationFactory.WaitForConditionAsync(async () =>
            await Factory.GetQueueDepthAsync(StockServiceRegistration.ShipmentCreatedErrorQueue) == before + 1);

        (await Factory.GetQueueDepthAsync(StockServiceRegistration.ShipmentCreatedErrorQueue)).ShouldBe(before + 1);
    }

    private static ShipmentCreatedEvent CreateShipmentCreatedEvent(string orderId, string product, int quantity) => new(
        Guid.NewGuid(),
        orderId,
        "DHL",
        new ShipmentAddress("Main St 1", "Berlin", "10115"),
        "receiver@example.com",
        [new ShipmentProduct(product, quantity)]);
}
