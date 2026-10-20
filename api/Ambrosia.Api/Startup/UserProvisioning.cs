using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// The one way a User comes into being for a Clerk ID: a first sign-in and
/// the fixture seed both go through here, so a seeded owner is the same User
/// their first sign-in would have made (ADR-0014).
/// </summary>
public static class UserProvisioning
{
    public static async Task<Guid> FindOrCreateAsync(
        AmbrosiaDbContext db,
        string clerkUserId,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var existing = await FindAsync(db, clerkUserId, cancellationToken);
        if (existing is { } id)
        {
            return id;
        }

        // A browser opening the app sends several first requests at once. In
        // SQL rather than an add, so the ones that lose the race to insert
        // skip it on the unique index instead of failing, and read back the
        // row the winner made.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO users (id, clerk_user_id, created_at)
            VALUES ({Guid.NewGuid()}, {clerkUserId}, {time.GetUtcNow()})
            ON CONFLICT (clerk_user_id) DO NOTHING
            """,
            cancellationToken);

        return await FindAsync(db, clerkUserId, cancellationToken)
            ?? throw new InvalidOperationException($"The User for '{clerkUserId}' was neither found nor made.");
    }

    private static Task<Guid?> FindAsync(AmbrosiaDbContext db, string clerkUserId, CancellationToken cancellationToken) =>
        db.Users
            .Where(u => u.ClerkUserId == clerkUserId)
            .Select(u => (Guid?)u.Id)
            .SingleOrDefaultAsync(cancellationToken);
}
