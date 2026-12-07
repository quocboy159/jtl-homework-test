using Microsoft.EntityFrameworkCore;

namespace Check.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>()
            .HasIndex(c => c.Address.PostalCode);

        modelBuilder.Entity<Order>()
            .ComplexCollection(o => o.Lines, b => b.ToJson());

        modelBuilder.Entity<Order>()
            .HasIndex("Lines[].Sku");

        modelBuilder.Entity<Order>()
            .Property(o => o.Amount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<PhysicalProduct>();
        modelBuilder.Entity<DigitalProduct>();

        modelBuilder.Entity<Product>()
            .UseTptMappingStrategy()
            .ComplexProperty(p => p.Details, b => b.ToJson());

        modelBuilder.Entity<Product>()
            .Property(p => p.Details.Description)
            .HasMaxLength(500);

        modelBuilder.Entity<Shipment>()
            .HasOne<Order>()
            .WithMany()
            .HasForeignKey(s => s.OrderId)
            .ExcludeForeignKeyFromMigrations();
    }
}
