using Ambrosia.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ambrosia.Api.Data;

public sealed class BacklogEntryConfiguration : IEntityTypeConfiguration<BacklogEntry>
{
    public void Configure(EntityTypeBuilder<BacklogEntry> entity)
    {
        entity.ToTable("backlog_entries");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        entity.Property(e => e.UserId).HasColumnName("user_id");
        entity.Property(e => e.ProjectId).HasColumnName("project_id");
        entity.Property(e => e.DateAdded).HasColumnName("date_added");
        entity.Property(e => e.Recommender).HasColumnName("recommender").HasMaxLength(200);
        // The migration that adds it leaves existing entries not priority.
        entity.Property(e => e.Priority).HasColumnName("priority");
        entity.Property(e => e.DateRecommended).HasColumnName("date_recommended");

        entity.HasOne(e => e.Project)
            .WithMany(p => p.BacklogEntries)
            .HasForeignKey(e => e.ProjectId)
            // Leaving the Backlog leaves the Project: it is kept and reused if
            // the Project is added again. ADR-0012.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            // Deleting a User is done by hand (ADR-0014), and must not take
            // their data with it unasked.
            .OnDelete(DeleteBehavior.Restrict);

        // A Project is either in a user's Backlog or not.
        entity.HasIndex(e => new { e.UserId, e.ProjectId }).IsUnique();
    }
}
