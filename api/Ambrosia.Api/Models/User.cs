namespace Ambrosia.Api.Models;

/// <summary>
/// A person signed in to Ambrosia: the Guid every Review and Backlog Entry is
/// owned by. Nothing else about them is stored — name, email and avatar belong
/// to the identity provider, read in the browser. ADR-0014.
/// </summary>
public sealed class User
{
    /// <summary>
    /// EF materialises through this and writes the private setters directly.
    /// Everything else goes through <see cref="Create"/>.
    /// </summary>
    private User()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>
    /// The identity provider's key for them, held as an external key rather
    /// than used as <see cref="Id"/>, so changing providers changes this column
    /// and no foreign key. Null while unclaimed: a User made from data that
    /// predates sign-in, waiting for its owner's Clerk ID to be bound by hand.
    /// </summary>
    public string? ClerkUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// Always claimed: a User made in code is made for a Clerk ID, and
    /// unclaimed rows only ever come from the migration. No <c>Result</c>:
    /// nothing here is a rule an argument could break.
    /// </summary>
    public static User Create(Guid id, string clerkUserId, DateTimeOffset createdAt) =>
        new()
        {
            Id = id,
            ClerkUserId = clerkUserId,
            CreatedAt = createdAt,
        };
}
