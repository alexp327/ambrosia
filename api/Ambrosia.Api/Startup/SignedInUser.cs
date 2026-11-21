using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Microsoft.IdentityModel.JsonWebTokens;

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

        var clerkUserId = context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(clerkUserId))
        {
            // A valid token that names nobody cannot be anybody's library.
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var userId = await UserProvisioning.FindOrCreateAsync(db, clerkUserId, time, context.RequestAborted);
        user.Resolve(userId);
        Telemetry.TagUser(context, userId);
        await next(context);
    }
}
