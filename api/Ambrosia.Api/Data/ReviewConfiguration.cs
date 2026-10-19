using Ambrosia.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ambrosia.Api.Data;

public sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> entity)
    {
        entity.ToTable("reviews");
        entity.HasKey(r => r.Id);
        entity.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        entity.Property(r => r.UserId).HasColumnName("user_id");
        entity.Property(r => r.ProjectId).HasColumnName("project_id");
        entity.Property(r => r.Rating).HasColumnName("rating");
        entity.Property(r => r.Notes).HasColumnName("notes");
        entity.Property(r => r.Highlights).HasColumnName("highlights");
        entity.Property(r => r.Recommender).HasColumnName("recommender").HasMaxLength(200);
        entity.Property(r => r.DateReviewed).HasColumnName("date_reviewed");
        entity.Property(r => r.OwnedPhysically).HasColumnName("owned_physically");
        // The migration that adds it leaves existing Reviews with none.
        entity.Property(r => r.DateRecommended).HasColumnName("date_recommended");
        entity.HasOne(r => r.Project)
            .WithMany(p => p.Reviews)
            .HasForeignKey(r => r.ProjectId)
            // A Project exists independently of whether anyone reviewed it,
            // so deleting a Review must leave its Project alone — and a
            // Project with Reviews cannot be deleted out from under them.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(r => r.UserId)
            // Deleting a User is done by hand (ADR-0014), and must not take
            // their data with it unasked.
            .OnDelete(DeleteBehavior.Restrict);

        // One Review per Project per user: revisiting revises in place.
        entity.HasIndex(r => new { r.UserId, r.ProjectId }).IsUnique();

        // The domain rejects an out-of-range rating first; this is the backstop
        // that keeps ratings comparable whatever writes the row.
        entity.ToTable(table => table.HasCheckConstraint(
            "ck_reviews_rating_range", "rating >= 1 AND rating <= 10"));
    }
}
