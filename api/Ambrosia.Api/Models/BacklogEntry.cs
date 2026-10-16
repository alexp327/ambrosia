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
    /// <see cref="ReviseRecommender"/>, <see cref="RevisePriority"/> and
    /// <see cref="ReviseDateRecommended"/>.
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
    /// Whether the reviewer most wants to hear this one: such entries lead the
    /// Backlog's default order. Yes or no, no levels, and an entry's alone: it
    /// is not carried into a Review, and an entry removed and added again
    /// starts without it.
    /// </summary>
    public bool Priority { get; private set; }

    /// <summary>
    /// The day the Recommender suggested the Project, when the reviewer knows
    /// it. A day, not an instant, and separate from <see cref="DateAdded"/>
    /// though often the same: one is when someone said to listen, the other
    /// when it went into the Backlog. Nothing orders the two.
    /// </summary>
    public DateOnly? DateRecommended { get; private set; }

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
        bool priority,
        DateOnly? dateRecommended,
        bool projectIsNew) =>
        new()
        {
            Id = id,
            UserId = userId,
            ProjectId = project.Id,
            Project = projectIsNew ? project : null!,
            DateAdded = dateAdded,
            Recommender = recommender ?? string.Empty,
            Priority = priority,
            DateRecommended = dateRecommended,
        };

    /// <summary>
    /// Filled in or corrected later, often once the reviewer remembers who it
    /// was. Empty clears it.
    /// </summary>
    public void ReviseRecommender(string recommender) => Recommender = recommender;

    /// <summary>Marked or unmarked as interests shift.</summary>
    public void RevisePriority(bool priority) => Priority = priority;

    /// <summary>Filled in, corrected or cleared once the reviewer remembers.</summary>
    public void ReviseDateRecommended(DateOnly? dateRecommended) => DateRecommended = dateRecommended;
}
