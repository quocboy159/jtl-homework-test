using Microsoft.EntityFrameworkCore;

namespace Stocks.Data;

public class ProductStock
{
    public Guid Id { get; set; }
    public string ProductName { get; set; } = null!;
    public int AvailableQuantity { get; set; }
    public DateTime LastUpdatedAt { get; set; }
}

// One row per order whose stock was decreased (written by the ShipmentCreated consumer).
// RestoredAt is the "given back once" marker: the restore flips it from null in one UPDATE.
public class ProcessedOrder
{
    public Guid Id { get; set; }
    public string OrderId { get; set; } = null!;
    public DateTime ProcessedAt { get; set; }
    public DateTime? RestoredAt { get; set; }
}

public sealed class StocksDbContext(DbContextOptions<StocksDbContext> options) : DbContext(options)
{
    public DbSet<ProductStock> ProductStocks => Set<ProductStock>();

    public DbSet<ProcessedOrder> ProcessedOrders => Set<ProcessedOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductStock>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ProductName).IsUnique();
        });

        modelBuilder.Entity<ProcessedOrder>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.OrderId).IsUnique();   // the idempotency key
        });
    }
}
