#pragma warning disable EF9105, EF9106
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace Check.Data;

public sealed record OrderShipmentRow(string? OrderNumber, string? ShipmentNumber);
public sealed record RankedItem(string Name, int Rank);

public static class Queries
{
    public static Task<List<OrderShipmentRow>> GetReconciliationAsync(AppDbContext dbContext, CancellationToken ct) =>
        dbContext.Orders
            .FullJoin(
                dbContext.Shipments,
                order => order.Id,
                shipment => shipment.OrderId,
                (order, shipment) => new OrderShipmentRow(order.Number, shipment.Number))
            .ToListAsync(ct);

    public static Task<Customer?> GetTopCustomerAsync(AppDbContext dbContext, CancellationToken ct) =>
        dbContext.Customers.MaxByAsync(c => c.Orders.Count(), ct);

    public static Task<Order?> GetSmallestOrderAsync(AppDbContext dbContext, CancellationToken ct) =>
        dbContext.Orders.MinByAsync(o => o.Amount, ct);

    public static async Task<List<CatalogItem>> FindSimilarAsync(
        CatalogDbContext dbContext, SqlVector<float> queryEmbedding, CancellationToken ct)
    {
        var results = await dbContext.CatalogItems
            .VectorSearch(i => i.Embedding, queryEmbedding, "cosine")
            .OrderBy(r => r.Distance)
            .Take(5)
            .WithApproximate()
            .ToListAsync(ct);

        return results.Select(r => r.Value).ToList();
    }

    public static Task<List<RankedItem>> FullTextAsync(CatalogDbContext dbContext, CancellationToken ct) =>
        dbContext.CatalogItems
            .FreeTextTable<CatalogItem, int>("wireless headphones", i => i.Description, topN: 10)
            .Join(dbContext.CatalogItems, r => r.Key, i => i.Id, (r, i) => new RankedItem(i.Name, r.Rank))
            .OrderByDescending(r => r.Rank)
            .ToListAsync(ct);

    public static Task<List<CatalogItem>> JsonAsync(CatalogDbContext dbContext, CancellationToken ct) =>
        dbContext.CatalogItems
            .Where(i => EF.Functions.JsonPathExists(i.Metadata!, "$.color"))
            .Where(i => EF.Functions.JsonContains(i.Metadata!, "red", "$.color") == 1)
            .ToListAsync(ct);

    public static Task<List<Employee>> HistoryAsync(CatalogDbContext dbContext, CancellationToken ct) =>
        dbContext.Employees
            .TemporalAll()
            .OrderBy(e => e.PeriodStart)
            .ToListAsync(ct);

    public static Task<List<DateTime>> DaysAsync(CatalogDbContext dbContext, CancellationToken ct) =>
        dbContext.Employees
            .Select(e => EF.Functions.DateTrunc("day", e.PeriodStart))
            .ToListAsync(ct);
}
