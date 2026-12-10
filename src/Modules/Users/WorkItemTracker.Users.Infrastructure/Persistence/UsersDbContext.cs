using Microsoft.EntityFrameworkCore;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.Infrastructure.Persistence;

/// <summary>
/// The Users module's own database. No other module uses this context.
/// </summary>
public sealed class UsersDbContext(DbContextOptions<UsersDbContext> options) : DbContext(options)
{
    /// <summary>The database schema that holds every Users table and the Users migration history.</summary>
    public const string Schema = "users";

    public DbSet<User> Users => Set<User>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<User>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Property(UserConfiguration.NormalizedUsername).CurrentValue =
                    entry.Entity.Username.NormalizedValue;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new UserConfiguration());
    }
}
