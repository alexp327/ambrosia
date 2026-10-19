using Ambrosia.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ambrosia.Api.Data;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> entity)
    {
        entity.ToTable("users");
        entity.HasKey(u => u.Id);
        entity.Property(u => u.Id).HasColumnName("id").ValueGeneratedNever();
        entity.Property(u => u.ClerkUserId).HasColumnName("clerk_user_id");
        entity.Property(u => u.CreatedAt).HasColumnName("created_at");

        // One User per Clerk ID. Postgres treats nulls as distinct, so any
        // number of Users can sit unclaimed at once.
        entity.HasIndex(u => u.ClerkUserId).IsUnique();
    }
}
