using Common.Domain.Handlers;
using Common.Domain.Results;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using StockService.Infrastructure.Database;
using StockService.PublicApi.Contracts;
using StockService.Features.Features.Shared.Errors;

namespace StockService.Features.Features.DecreaseStock;

public record DecreaseStockRequest(string OrderId, List<ProductStock> Products);

public interface IDecreaseStockHandler : IHandler
{
    Task<Result<Success>> HandleAsync(DecreaseStockRequest request, CancellationToken cancellationToken);
}

public sealed class DecreaseStockHandler(
    StocksDbContext dbContext,
    IValidator<DecreaseStockRequest> validator,
    ILogger<DecreaseStockHandler> logger)
    : IDecreaseStockHandler
{
    public async Task<Result<Success>> HandleAsync(
        DecreaseStockRequest request,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            return validationResult.ToDomainErrors();
        }

        var alreadyProcessed = await dbContext.ProcessedOrders
            .AnyAsync(x => x.OrderId == request.OrderId, cancellationToken);

        if (alreadyProcessed)
        {
            logger.LogInformation("Stock for order '{OrderId}' was already decreased, skipping", request.OrderId);
            return Result.Success;
        }

        var stocks = await GetProductStocksAsync(request.Products, cancellationToken);

        var errors = VerifyProductQuantities(request.Products, stocks).ToList();
        if (errors.Count > 0)
        {
            return errors;
        }

        foreach (var product in request.Products)
        {
            var stock = stocks[product.ProductName];

            stock.AvailableQuantity -= product.Quantity;
            stock.LastUpdatedAt = DateTime.UtcNow;
        }

        dbContext.ProcessedOrders.Add(new StockService.Domain.Entities.ProcessedOrder
        {
            Id = Guid.NewGuid(),
            OrderId = request.OrderId,
            ProcessedAt = DateTime.UtcNow
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent delivery of the same order won the race; the unique index on OrderId kept stock right
            logger.LogInformation("Stock for order '{OrderId}' was decreased by a concurrent delivery, skipping", request.OrderId);
            return Result.Success;
        }

        return Result.Success;
    }

    private static IEnumerable<Error> VerifyProductQuantities(
        List<ProductStock> products,
        Dictionary<string, StockService.Domain.Entities.ProductStock> stocks)
    {
        foreach (var product in products)
        {
            if (!stocks.TryGetValue(product.ProductName, out var stock))
            {
                yield return StockErrors.ProductNotFound(product.ProductName);
                continue;
            }

            if (stock.AvailableQuantity < product.Quantity)
            {
                yield return StockErrors.InsufficientStocks(product.ProductName, product.Quantity, stock.AvailableQuantity);
            }
        }
    }

    private async Task<Dictionary<string, StockService.Domain.Entities.ProductStock>> GetProductStocksAsync(
        List<ProductStock> products,
        CancellationToken cancellationToken)
    {
        var productNames = products.Select(x => x.ProductName).ToList();

        var stocks = await dbContext.ProductStocks
            .Where(x => productNames.Contains(x.ProductName))
            .ToDictionaryAsync(x => x.ProductName, x => x, cancellationToken);

        return stocks;
    }
}
