using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkItemTracker.Users.Domain;

namespace WorkItemTracker.Users.Infrastructure.Persistence;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    /// <summary>
    /// A column that only the database knows about. It holds the lowercase username, so uniqueness
    /// can be checked without regard to letter case and without adding a persistence detail to the domain.
    /// </summary>
    public const string NormalizedUsername = "NormalizedUsername";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id)
            .HasConversion(id => id.Value, value => new UserId(value))
            .ValueGeneratedNever();

        builder.Property(user => user.Username)
            .HasConversion(username => username.Value, value => Username.FromDatabase(value))
            .HasMaxLength(Username.MaxLength)
            .IsRequired();

        builder.Property<string>(NormalizedUsername)
            .HasMaxLength(Username.MaxLength)
            .IsRequired();

        // The in-memory provider ignores this index; a relational database would enforce it.
        builder.HasIndex(NormalizedUsername).IsUnique();
    }
}
