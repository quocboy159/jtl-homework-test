using Dapr;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Shipments.PublicApi;
using Stocks.Data;

namespace Stocks.Features.RestoreStock;

// Subscriber side. Dapr POSTs each event here. The answer decides what happens to the message:
//   200, empty body       -> SUCCESS, acked
//   200 {"status":"RETRY"} -> redelivered (counts against the resiliency retries)
//   200 {"status":"DROP"}  -> to the dead letter topic if one is set, else gone
//   404                   -> same as DROP. Never use it for "nothing to do"
//   any other status       -> retried, then dead-lettered when the retries run out
public static class RestoreStockSubscriber
{
    public const string Route = "/events/shipment-cancelled";

    public static IEndpointRouteBuilder MapRestoreStockSubscriber(this IEndpointRouteBuilder app, string daprPolicy)
    {
        app.MapPost(Route, Handle)
            .WithTopic(new TopicOptions
            {
                PubsubName = ShipmentsPubSub.Name,
                Name = ShipmentsPubSub.ShipmentCancelledTopic,
                DeadLetterTopic = ShipmentsPubSub.ShipmentCancelledDeadLetterTopic
            })
            .RequireAuthorization(daprPolicy)   // only the sidecar (dapr-api-token), never a user JWT
            .ExcludeFromDescription();

        return app;
    }

    private static async Task<IResult> Handle(
        ShipmentCancelledEvent shipmentCancelled,
        RestoreStockHandler handler,
        ILogger<RestoreStockHandler> logger,
        CancellationToken cancellationToken)
    {
        // Missing UseCloudEvents() or a wrong contract binds to nulls instead of failing.
        if (string.IsNullOrWhiteSpace(shipmentCancelled.OrderId) ||
            shipmentCancelled.Products is not { Count: > 0 } ||
            shipmentCancelled.Products.Any(x => x.Quantity <= 0))
        {
            logger.LogWarning("Invalid ShipmentCancelled event for shipment {ShipmentId}, dead-lettering", shipmentCancelled.ShipmentId);
            return Results.Ok(new { status = "DROP" });
        }

        var outcome = await handler.HandleAsync(shipmentCancelled, cancellationToken);

        return outcome == RestoreStockOutcome.ConcurrentDecrease
            ? Results.Ok(new { status = "RETRY" })
            : Results.Ok();
    }
}

public enum RestoreStockOutcome
{
    Restored,
    AlreadyRestored,
    NeverDecreased,
    ConcurrentDecrease
}

public sealed class RestoreStockHandler(StocksDbContext dbContext, ILogger<RestoreStockHandler> logger)
{
    public async Task<RestoreStockOutcome> HandleAsync(ShipmentCancelledEvent shipmentCancelled, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var orderId = shipmentCancelled.OrderId;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Claim the restore. Of two parallel deliveries only one UPDATE matches RestoredAt == null.
        var claimed = await dbContext.ProcessedOrders
            .Where(x => x.OrderId == orderId && x.RestoredAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RestoredAt, now), cancellationToken);

        if (claimed == 0)
        {
            if (await dbContext.ProcessedOrders.AnyAsync(x => x.OrderId == orderId, cancellationToken))
            {
                logger.LogInformation("Stock for order {OrderId} was already restored, skipping", orderId);
                return RestoreStockOutcome.AlreadyRestored;
            }

            // Stock was never decreased (cancel overtook ShipmentCreated, or the decrease failed).
            // Write a restored marker so a late decrease for this order is skipped as "already processed".
            dbContext.ProcessedOrders.Add(new ProcessedOrder
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                ProcessedAt = now,
                RestoredAt = now
            });

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                logger.LogInformation("Order {OrderId} was decreased while cancelling, retrying", orderId);
                return RestoreStockOutcome.ConcurrentDecrease;
            }

            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("Stock for order {OrderId} was never decreased, nothing to restore", orderId);
            return RestoreStockOutcome.NeverDecreased;
        }

        foreach (var product in shipmentCancelled.Products)
        {
            // Relative update in SQL: no read-modify-write, no lost update.
            var updated = await dbContext.ProductStocks
                .Where(x => x.ProductName == product.Product)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AvailableQuantity, x => x.AvailableQuantity + product.Quantity)
                    .SetProperty(x => x.LastUpdatedAt, now), cancellationToken);

            if (updated == 0)
            {
                logger.LogWarning("Product {Product} of order {OrderId} no longer exists, not restored", product.Product, orderId);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Restored stock for order {OrderId}", orderId);
        return RestoreStockOutcome.Restored;
    }
}
