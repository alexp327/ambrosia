using Ambrosia.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Data;

public sealed class AmbrosiaDbContext(DbContextOptions<AmbrosiaDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<BacklogEntry> BacklogEntries => Set<BacklogEntry>();

    /// <summary>
    /// One <see cref="IEntityTypeConfiguration{TEntity}"/> per entity, applied
    /// by scan: mapping lives beside the entity it maps, not in a wall of
    /// fluent calls here.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AmbrosiaDbContext).Assembly);
}
