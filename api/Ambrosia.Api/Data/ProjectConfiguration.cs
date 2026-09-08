using Ambrosia.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ambrosia.Api.Data;

/// <summary>
/// How a <see cref="Project"/> is stored. EF writes the entity's private
/// setters directly, so nothing in <c>Models/</c> has to relax its rules to be
/// persistable.
/// </summary>
public sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> entity)
    {
        entity.ToTable("projects");
        entity.HasKey(p => p.Id);
        entity.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        entity.Property(p => p.MusicBrainzId).HasColumnName("musicbrainz_id");
        entity.Property(p => p.Artist).HasColumnName("artist").HasMaxLength(500);
        entity.Property(p => p.Title).HasColumnName("title").HasMaxLength(500);
        entity.Property(p => p.PrimaryType).HasColumnName("primary_type").HasMaxLength(50);
        entity.Property(p => p.SecondaryTypes).HasColumnName("secondary_types");
        entity.Property(p => p.FirstReleaseDate).HasColumnName("first_release_date").HasMaxLength(10);
        entity.Property(p => p.Genres).HasColumnName("genres");
        entity.Property(p => p.CoverArtUrl).HasColumnName("cover_art_url").HasMaxLength(2000);

        // Derived on read from the two stored classifications, never stored:
        // collapsing it into a column would discard what it was derived from.
        entity.Ignore(p => p.DisplayType);

        // ADR-0001: the MBID is the Project's identity, so one row per MBID.
        entity.HasIndex(p => p.MusicBrainzId).IsUnique();
    }
}
