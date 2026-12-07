using Microsoft.EntityFrameworkCore;
using Shipping.Domain.Carriers;
using Shipping.Domain.Shipments;

namespace Shipping.Infrastructure.Database;

public sealed class ShippingDbContext(DbContextOptions<ShippingDbContext> options) : DbContext(options)
{
    public DbSet<Shipment> Shipments => Set<Shipment>();

    public DbSet<Carrier> Carriers => Set<Carrier>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<ShipmentId>().HaveConversion<StronglyTypedIdValueConverter<ShipmentId, Guid>>();
        configurationBuilder.Properties<CarrierId>().HaveConversion<StronglyTypedIdValueConverter<CarrierId, Guid>>();
        configurationBuilder.Properties<ShipmentItemId>().HaveConversion<StronglyTypedIdValueConverter<ShipmentItemId, long>>();

        configurationBuilder.Properties<ShipmentNumber>()
            .HaveConversion<ShipmentNumberConverter>()
            .HaveMaxLength(ShipmentNumber.MaxLength);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Carrier>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<Shipment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.HasIndex(x => x.Number).IsUnique();

            entity.HasOne<Carrier>().WithMany().HasForeignKey(x => x.CarrierId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Carrier>().WithMany().HasForeignKey(x => x.BackupCarrierId).OnDelete(DeleteBehavior.Restrict);

            entity.ComplexProperty(x => x.Address, address =>
            {
                address.Property(a => a.Street).HasMaxLength(200);
                address.Property(a => a.City).HasMaxLength(100);
                address.Property(a => a.Zip).HasMaxLength(10);
            });

            entity.ComplexProperty(x => x.ReturnAddress);

            entity.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.ShipmentId);
            entity.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ShipmentItem>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Product).HasMaxLength(200).IsRequired();
        });
    }
}
