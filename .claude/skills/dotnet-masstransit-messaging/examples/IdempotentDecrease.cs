// Stocks service: consume ShipmentCreatedEvent, reserve stock once per order, publish a failure
// event when the business says no. Consumer in Events/, handler in Features/ReserveStock/.
// ProcessedOrder has a unique index on OrderId; Failures is a JSON column (EF Core 10 complex collection).
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipmentService.PublicApi;
using StockService.Domain;
using StockService.Infrastructure;
using StockService.PublicApi;

namespace StockService.Features;

public sealed class ShipmentCreatedConsumer(
    ReserveStockHandler handler,
    ILogger<ShipmentCreatedConsumer> logger)
    : IConsumer<ShipmentCreatedEvent>
{
    public async Task Consume(ConsumeContext<ShipmentCreatedEvent> context)
    {
        var message = context.Message;
        var products = message.Products.Select(x => new ProductQuantity(x.Product, x.Quantity)).ToList();

        // Transient errors (database down, timeouts) throw out of the handler: retry, then _error.
        var result = await handler.HandleAsync(message.OrderId, products, context.CancellationToken);
        if (result.Outcome != ReservationOutcome.Rejected)
        {
            return;
        }

        // Business failure: don't throw, tell the other side with an event. A duplicate of a
        // rejected order publishes it again, which also closes the "saved but not published" gap.
        logger.LogWarning("Stock reservation failed for order '{OrderId}': {ErrorCodes}",
            message.OrderId, result.Failures.Select(x => x.ErrorCode));

        var failures = result.Failures.Select(x => new StockReservationFailure(x.Product, x.ErrorCode)).ToList();
        await context.Publish(
            new StockReservationFailedEvent(message.OrderId, failures, DateTime.UtcNow),
            context.CancellationToken);
    }
}

public sealed record ProductQuantity(string Product, int Quantity);

public sealed record ReserveStockResult(ReservationOutcome Outcome, IReadOnlyList<ReservationFailure> Failures);

public sealed class ReserveStockHandler(StocksDbContext dbContext, ILogger<ReserveStockHandler> logger)
{
    public async Task<ReserveStockResult> HandleAsync(
        string orderId,
        IReadOnlyList<ProductQuantity> products,
        CancellationToken cancellationToken)
    {
        // Dedupe by business key (OrderId), never by MessageId: a republished event gets a new MessageId.
        var processed = await dbContext.ProcessedOrders.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrderId == orderId, cancellationToken);

        if (processed is not null)
        {
            logger.LogInformation("Order '{OrderId}' was already handled ({Outcome}), skipping", orderId, processed.Outcome);
            return new ReserveStockResult(processed.Outcome, processed.Failures);
        }

        var failures = await FindFailuresAsync(products, cancellationToken);
        if (failures.Count > 0)
        {
            return await SaveOutcomeAsync(orderId, ReservationOutcome.Rejected, failures, cancellationToken);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        foreach (var product in products)
        {
            // Guarded update: concurrent consumers can't take the same units twice (no read-modify-write).
            var updated = await dbContext.ProductStocks
                .Where(x => x.ProductName == product.Product && x.AvailableQuantity >= product.Quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.AvailableQuantity, x => x.AvailableQuantity - product.Quantity)
                    .SetProperty(x => x.LastUpdatedAt, DateTime.UtcNow), cancellationToken);

            if (updated == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return await SaveOutcomeAsync(orderId, ReservationOutcome.Rejected,
                    [new ReservationFailure(product.Product, "Stocks.InsufficientStocks")], cancellationToken);
            }
        }

        // The marker commits in the same transaction as the decrements: both or neither.
        var result = await SaveOutcomeAsync(orderId, ReservationOutcome.Reserved, [], cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<List<ReservationFailure>> FindFailuresAsync(
        IReadOnlyList<ProductQuantity> products,
        CancellationToken cancellationToken)
    {
        var names = products.Select(x => x.Product).ToList();
        var stocks = await dbContext.ProductStocks.AsNoTracking()
            .Where(x => names.Contains(x.ProductName))
            .ToDictionaryAsync(x => x.ProductName, x => x.AvailableQuantity, cancellationToken);

        var failures = new List<ReservationFailure>();
        foreach (var product in products)
        {
            if (!stocks.TryGetValue(product.Product, out var available))
            {
                failures.Add(new ReservationFailure(product.Product, "Stocks.ProductNotFound"));
            }
            else if (available < product.Quantity)
            {
                failures.Add(new ReservationFailure(product.Product, "Stocks.InsufficientStocks"));
            }
        }

        return failures;
    }

    private async Task<ReserveStockResult> SaveOutcomeAsync(
        string orderId,
        ReservationOutcome outcome,
        List<ReservationFailure> failures,
        CancellationToken cancellationToken)
    {
        dbContext.ProcessedOrders.Add(new ProcessedOrder
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            Outcome = outcome,
            Failures = failures,
            ProcessedAt = DateTime.UtcNow
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent copy of the same message won the unique index. Rethrow: the retry reads
            // the winner's marker and returns its outcome (the transaction rolls back on dispose).
            logger.LogInformation("Order '{OrderId}' is being handled by another consumer", orderId);
            throw;
        }

        return new ReserveStockResult(outcome, failures);
    }
}
