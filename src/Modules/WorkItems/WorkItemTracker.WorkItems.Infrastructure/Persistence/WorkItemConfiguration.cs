using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkItemTracker.WorkItems.Domain;

namespace WorkItemTracker.WorkItems.Infrastructure.Persistence;

internal sealed class WorkItemConfiguration : IEntityTypeConfiguration<WorkItem>
{
    public void Configure(EntityTypeBuilder<WorkItem> builder)
    {
        builder.HasKey(workItem => workItem.Id);
        builder.Property(workItem => workItem.Id)
            .HasConversion(id => id.Value, value => new WorkItemId(value))
            .ValueGeneratedNever();

        builder.Property(workItem => workItem.Name)
            .HasConversion(name => name.Value, value => WorkItemName.FromDatabase(value))
            .HasMaxLength(WorkItemName.MaxLength)
            .IsRequired();

        builder.Property(workItem => workItem.AssigneeId)
            .HasConversion(assigneeId => assigneeId.Value, value => AssigneeId.FromDatabase(value))
            .IsRequired();

        builder.Property(workItem => workItem.CreatedAtUtc).IsRequired();

        // The list query filters by assignee and orders by creation time.
        builder.HasIndex(workItem => new { workItem.AssigneeId, workItem.CreatedAtUtc });
    }
}
