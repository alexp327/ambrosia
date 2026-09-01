using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Data;

public sealed class AmbrosiaDbContext(DbContextOptions<AmbrosiaDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();

    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>(entity =>
        {
            entity.ToTable("projects");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(p => p.MusicBrainzId).HasColumnName("musicbrainz_id").HasMaxLength(36);
            entity.Property(p => p.ArtistCredit).HasColumnName("artist_credit").HasMaxLength(500);
            entity.Property(p => p.Title).HasColumnName("title").HasMaxLength(500);
            entity.Property(p => p.PrimaryType).HasColumnName("primary_type").HasMaxLength(50);
            entity.Property(p => p.SecondaryTypes).HasColumnName("secondary_types");
            entity.Property(p => p.FirstReleaseDate).HasColumnName("first_release_date").HasMaxLength(10);
            entity.Property(p => p.Genres).HasColumnName("genres");
            entity.Property(p => p.CoverArtUrl).HasColumnName("cover_art_url").HasMaxLength(2000);

            // ADR-0001: the MBID is the Project's identity, so one row per MBID.
            entity.HasIndex(p => p.MusicBrainzId).IsUnique();
        });

        modelBuilder.Entity<Review>(entity =>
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
            entity.Property(r => r.OwnsVinyl).HasColumnName("owns_vinyl");
            entity.Property(r => r.NeedsReduxReview).HasColumnName("needs_redux_review");

            entity.HasOne(r => r.Project)
                .WithMany()
                .HasForeignKey(r => r.ProjectId)
                // A Project exists independently of whether anyone reviewed it,
                // so deleting a Review must leave its Project alone — and a
                // Project with Reviews cannot be deleted out from under them.
                .OnDelete(DeleteBehavior.Restrict);

            // One Review per Project per user: revisiting revises in place.
            entity.HasIndex(r => new { r.UserId, r.ProjectId }).IsUnique();

            // The API rejects an out-of-range rating first; this is the backstop
            // that keeps ratings comparable whatever writes the row.
            entity.ToTable(table => table.HasCheckConstraint(
                "ck_reviews_rating_range", "rating >= 1 AND rating <= 10"));
        });
    }
}
