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

    /// <summary>
    /// The unique index that guarantees one user per username. <see cref="UserRepository"/> recognizes
    /// a violation of this index by its name.
    /// </summary>
    public const string NormalizedUsernameUniqueIndex = "ux_users_normalized_username";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id)
            .HasColumnName("id")
            .HasConversion(id => id.Value, value => new UserId(value))
            .ValueGeneratedNever();

        builder.Property(user => user.Username)
            .HasColumnName("username")
            .HasConversion(username => username.Value, value => Username.FromDatabase(value))
            .HasMaxLength(Username.MaxLength)
            .IsRequired();

        builder.Property<string>(NormalizedUsername)
            .HasColumnName("normalized_username")
            .HasMaxLength(Username.MaxLength)
            .IsRequired();

        // The handler checks first; this index is the guarantee when two requests arrive at the same moment.
        builder.HasIndex(NormalizedUsername)
            .IsUnique()
            .HasDatabaseName(NormalizedUsernameUniqueIndex);
    }
}
