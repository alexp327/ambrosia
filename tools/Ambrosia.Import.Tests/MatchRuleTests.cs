using Ambrosia.Api.Models;
using Ambrosia.Import;

namespace Ambrosia.Import.Tests;

/// <summary>
/// The one piece of judgment in the importer, and the only part of it that could
/// quietly corrupt a collection. It is a pure function over a row and the
/// candidates a search returned, so every interesting case is a function call
/// rather than four hundred rows and a service that fails one call in four.
/// </summary>
public sealed class MatchRuleTests
{
    private static readonly SpreadsheetRow Row = new() { Artist = "Nas", Title = "Illmatic" };

    private static ProjectCandidate Candidate(string artist, int score, string title = "Illmatic") => new()
    {
        MusicBrainzId = Guid.NewGuid(),
        Artist = artist,
        Title = title,
        Score = score,
    };

    [Fact]
    public void A_high_scoring_candidate_by_the_right_artist_matches()
    {
        var illmatic = Candidate("Nas", 100);

        Assert.Equal(illmatic, MatchRule.Match(Row, [illmatic]));
    }

    [Fact]
    public void A_high_scoring_candidate_by_a_different_artist_does_not()
    {
        // The title is right and the catalogue is confident, and it is still
        // somebody else's record.
        Assert.Null(MatchRule.Match(Row, [Candidate("Nas Prime", 100)]));
    }

    [Fact]
    public void A_low_scoring_candidate_does_not()
    {
        Assert.Null(MatchRule.Match(Row, [Candidate("Nas", MatchRule.MinimumScore - 1)]));
    }

    [Fact]
    public void Nothing_at_all_does_not()
    {
        Assert.Null(MatchRule.Match(Row, []));
    }

    /// <summary>
    /// A tie is the catalogue saying it cannot tell these apart either, usually
    /// a reissue with its own release-group. Picking one would be a guess, and a
    /// guess is how a collection quietly gains the wrong record.
    /// </summary>
    [Fact]
    public void Two_equally_good_candidates_do_not()
    {
        Assert.Null(MatchRule.Match(Row, [Candidate("Nas", 100), Candidate("Nas", 100)]));
    }

    [Fact]
    public void The_best_of_several_unequal_candidates_matches()
    {
        var best = Candidate("Nas", 100);

        Assert.Equal(best, MatchRule.Match(Row, [Candidate("Nas", 96), best, Candidate("Nas", 95)]));
    }

    /// <summary>
    /// The spreadsheet was typed by a person over several years. None of these
    /// differences make it a different artist, and each of them would otherwise
    /// cost a minute of attention.
    /// </summary>
    [Theory]
    [InlineData("nas")]
    [InlineData("NAS ")]
    public void Case_and_spacing_do_not_make_it_a_different_artist(string spelling)
    {
        Assert.NotNull(MatchRule.Match(Row with { Artist = spelling }, [Candidate("Nas", 100)]));
    }

    [Fact]
    public void Neither_do_accents_or_punctuation()
    {
        var row = new SpreadsheetRow { Artist = "Beyonce!", Title = "Lemonade" };

        Assert.NotNull(MatchRule.Match(row, [Candidate("Beyoncé", 100, "Lemonade")]));
    }

    /// <summary>
    /// A word is not punctuation. "The Verve" and "Verve" are two artists, and a
    /// rule that can be wrong about that is not worth the minute it saves.
    /// </summary>
    [Fact]
    public void A_leading_the_is_a_difference_worth_a_person_looking()
    {
        var row = new SpreadsheetRow { Artist = "The Verve", Title = "Urban Hymns" };

        Assert.Null(MatchRule.Match(row, [Candidate("Verve", 100, "Urban Hymns")]));
    }
}
