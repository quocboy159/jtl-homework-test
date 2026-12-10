using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.Infrastructure.Persistence;

internal sealed class WorkItemConfiguration : IEntityTypeConfiguration<WorkItem>
{
    public void Configure(EntityTypeBuilder<WorkItem> builder)
    {
        builder.ToTable("work_items");

        builder.HasKey(workItem => workItem.Id);
        builder.Property(workItem => workItem.Id)
            .HasColumnName("id")
            .HasConversion(id => id.Value, value => new WorkItemId(value))
            .ValueGeneratedNever();

        builder.Property(workItem => workItem.Name)
            .HasColumnName("name")
            .HasConversion(name => name.Value, value => WorkItemName.FromDatabase(value))
            .HasMaxLength(WorkItemName.MaxLength)
            .IsRequired();

        // No foreign key to the Users schema: each module owns its data (docs/adr/0001, docs/adr/0002).
        builder.Property(workItem => workItem.AssigneeId)
            .HasColumnName("assignee_id")
            .HasConversion(assigneeId => assigneeId.Value, value => AssigneeId.FromDatabase(value))
            .IsRequired();

        builder.Property(workItem => workItem.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        // The list query filters by assignee and orders by creation time, then by identifier.
        builder.HasIndex(workItem => new { workItem.AssigneeId, workItem.CreatedAtUtc, workItem.Id })
            .HasDatabaseName("ix_work_items_assignee_id_created_at_utc_id");
    }
}
