#pragma warning disable EF9105
using Microsoft.EntityFrameworkCore;

namespace Check.Data;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();
    public DbSet<Employee> Employees => Set<Employee>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CatalogItem>()
            .HasVectorIndex(i => i.Embedding, "cosine");

        modelBuilder.HasFullTextCatalog("ftCatalog");

        modelBuilder.Entity<CatalogItem>()
            .HasFullTextIndex(i => i.Description)
            .UseKeyIndex("PK_CatalogItems")
            .UseCatalog("ftCatalog");

        modelBuilder.Entity<Employee>()
            .ToTable("Employees", b => b.IsTemporal(t =>
            {
                t.HasPeriodStart(e => e.PeriodStart);
                t.HasPeriodEnd(e => e.PeriodEnd);
            }));
    }
}
