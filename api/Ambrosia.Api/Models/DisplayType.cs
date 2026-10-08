using System.Linq.Expressions;

namespace Ambrosia.Api.Models;

/// <summary>
/// Collapses MusicBrainz's classification — a primary type plus zero or more
/// secondary types — into the single word a reviewer thinks in. Derived on
/// every read rather than stored: storing the collapsed value would discard
/// information that could not be recovered without re-fetching the Project.
/// </summary>
public static class DisplayType
{
    /// <summary>
    /// What MusicBrainz calls the classification. The reviewer's word for it is
    /// just "Mixtape", but the stored value is MusicBrainz's own, and getting
    /// this wrong shows a mixtape as an album.
    /// </summary>
    private const string MixtapeSecondaryType = "Mixtape/Street";

    private const string Mixtape = "Mixtape";

    /// <summary>
    /// Mixtape wins over the primary type, because a release-group MusicBrainz
    /// classifies as an album with a mixtape secondary type is, to a reviewer,
    /// a mixtape. Otherwise the primary type stands as MusicBrainz supplied it,
    /// which may be nothing at all.
    /// </summary>
    public static string? For(string? primaryType, IEnumerable<string> secondaryTypes) =>
        secondaryTypes.Any(type => string.Equals(type, MixtapeSecondaryType, StringComparison.OrdinalIgnoreCase))
            ? Mixtape
            : primaryType;

    /// <summary>
    /// <see cref="For"/> again, written so a database can run it: filtering
    /// and sorting by type happen in the query (ADR-0011), and a second copy of
    /// the rule anywhere else would let the list disagree with its own rows.
    /// Lower-casing both sides is the query's case-insensitive comparison.
    /// </summary>
    private static readonly Expression<Func<Project, string?>> Rule = project =>
        project.SecondaryTypes.Any(type => type.ToLower() == MixtapeSecondaryType.ToLower())
            ? Mixtape
            : project.PrimaryType;

    /// <summary>
    /// The display type of the Project <paramref name="project"/> reaches, fed
    /// into <paramref name="then"/>, as one expression. A query is over Reviews
    /// and the rule is about a Project, so the rule is spliced in where the
    /// query reaches its Project rather than written out again there.
    /// </summary>
    public static Expression<Func<T, TResult>> Of<T, TResult>(
        Expression<Func<T, Project>> project,
        Expression<Func<string?, TResult>> then)
    {
        var type = new Substitute(Rule.Parameters[0], project.Body).Visit(Rule.Body);
        var body = new Substitute(then.Parameters[0], type).Visit(then.Body);

        return Expression.Lambda<Func<T, TResult>>(body, project.Parameters);
    }

    private sealed class Substitute(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == parameter ? replacement : node;
    }
}
