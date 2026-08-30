using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Data;

public sealed class AmbrosiaDbContext(DbContextOptions<AmbrosiaDbContext> options) : DbContext(options)
{
    public DbSet<Placeholder> Placeholders => Set<Placeholder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Placeholder>(entity =>
        {
            entity.ToTable("placeholders");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(p => p.Label).HasColumnName("label").HasMaxLength(200);
            entity.Property(p => p.CreatedAt).HasColumnName("created_at");
        });
    }
}
