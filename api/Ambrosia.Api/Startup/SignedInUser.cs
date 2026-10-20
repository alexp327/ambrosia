using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ambrosia.Api.Startup;

/// <summary>
/// The current User as a request's token names them. Filled in once per
/// request by <see cref="SignedInUserResolution"/>, before any handler runs;
/// handlers see the Guid and never the Clerk ID.
/// </summary>
public sealed class SignedInUser : ICurrentUser
{
    private Guid? _id;

    public Guid Id => _id
        ?? throw new InvalidOperationException(
            "No User is signed in to this request. Only an authenticated endpoint can ask for one.");

    internal void Resolve(Guid id) => _id = id;
}

/// <summary>
/// Finds the User whose Clerk ID the token carries, making them on their first
/// request: there is no sign-up step and no webhook (ADR-0014).
/// </summary>
public sealed class SignedInUserResolution(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        SignedInUser user,
        AmbrosiaDbContext db,
        TimeProvider time)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var clerkUserId = context.User.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(clerkUserId))
        {
            // A valid token that names nobody cannot be anybody's library.
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        user.Resolve(await FindOrCreateAsync(db, clerkUserId, time, context.RequestAborted));
        await next(context);
    }

    private static async Task<Guid> FindOrCreateAsync(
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
