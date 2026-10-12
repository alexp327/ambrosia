namespace Ambrosia.Api.Models;

/// <summary>
/// One Project in one user's Backlog: something they mean to listen to and
/// review, whether for the first time or as a Redux Review. At most one per user
/// per Project, which the unique index enforces. ADR-0012.
///
/// It knows nothing about Reviews, and a Review knows nothing about it: a
/// backlogged Project may have one, or not.
/// </summary>
public sealed class BacklogEntry
{
    /// <summary>
    /// EF materialises through this and writes the private setters directly.
    /// Everything else goes through <see cref="Create"/> and
    /// <see cref="ReviseRecommender"/>.
    /// </summary>
    private BacklogEntry()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Never accepted from the client: it comes from configuration, as a Review's does.</summary>
    public Guid UserId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// Populated by a read that asked for it, or by <see cref="Create"/> when
    /// the Project is new — the same rule, and for the same reason, as
    /// <see cref="Review.Project"/>.
    /// </summary>
    public Project Project { get; private set; } = null!;

    /// <summary>
    /// When it went into the Backlog, set by the server. An instant rather than
    /// a day, so two added the same evening still wait in the order they came.
    /// </summary>
    public DateTimeOffset DateAdded { get; private set; }

    /// <summary>
    /// Free text, as a Review's is, and empty when there is none. Known when
    /// the Project is backlogged, often long before anyone reviews it.
    /// </summary>
    public string Recommender { get; private set; } = string.Empty;

    /// <summary>
    /// No <c>Result</c>: nothing here is a rule an argument could break. The one
    /// rule an entry has — one per user per Project — needs the database.
    ///
    /// When the Project is new it rides along on the navigation, so adding the
    /// entry inserts both in one write (ADR-0007). When it is not, only its
    /// identifier is taken: the row was read untracked, and attaching it would
    /// ask EF to insert it again.
    /// </summary>
    public static BacklogEntry Create(
        Guid id,
        Guid userId,
        Project project,
        DateTimeOffset dateAdded,
        string? recommender,
        bool projectIsNew) =>
        new()
        {
            Id = id,
            UserId = userId,
            ProjectId = project.Id,
            Project = projectIsNew ? project : null!,
            DateAdded = dateAdded,
            Recommender = recommender ?? string.Empty,
        };

    /// <summary>
    /// Filled in or corrected later, often once the reviewer remembers who it
    /// was. Empty clears it.
    /// </summary>
    public void ReviseRecommender(string recommender) => Recommender = recommender;
}
