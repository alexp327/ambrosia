using Ambrosia.Import;

namespace Ambrosia.Import.Tests;

/// <summary>
/// The files this tool reads and writes. What is asserted is what the developer
/// sees: a spreadsheet exported from a real sheet is read as reviews, and a file
/// they edit by hand comes back with the identifier they typed.
/// </summary>
public sealed class SpreadsheetFileTests
{
    [Fact]
    public void An_exported_sheet_is_read_as_reviews()
    {
        var rows = SpreadsheetFile.Read(
            """"
            Artist,Title,Rating,Notes,Highlights,Recommender,Date Reviewed,Owns Vinyl,Redux Review
            Nas,Illmatic,9,"Notes, with a comma","The one with the ""bassline""",A friend,1994-04-15,yes,no
            """");

        var row = Assert.Single(rows);
        Assert.Equal("Nas", row.Artist);
        Assert.Equal("Illmatic", row.Title);
        Assert.Equal(9, row.Rating);
        Assert.Equal("Notes, with a comma", row.Notes);
        Assert.Equal("The one with the \"bassline\"", row.Highlights);
        Assert.Equal(new DateOnly(1994, 4, 15), row.DateReviewed);
        Assert.True(row.OwnedPhysically);
        Assert.False(row.NeedsReduxReview);
        // Nothing matched it yet, so there is nothing to import it as.
        Assert.Null(row.MusicBrainzId);
        Assert.Null(row.Project);
    }

    [Fact]
    public void A_column_the_sheet_does_not_have_is_a_default_rather_than_a_failure()
    {
        var rows = SpreadsheetFile.Read(
            """
            artist,title,rating
            Radiohead,My Iron Lung,7
            """);

        var row = Assert.Single(rows);
        Assert.Equal(string.Empty, row.Notes);
        Assert.False(row.OwnedPhysically);
    }

    [Fact]
    public void A_day_first_date_is_read_the_way_it_was_typed()
    {
        var rows = SpreadsheetFile.Read(
            """
            artist,title,date reviewed
            Nas,Illmatic,03/04/2026
            """);

        Assert.Equal(new DateOnly(2026, 4, 3), Assert.Single(rows).DateReviewed);
    }

    /// <summary>
    /// The rescue path in one test: the developer opens the unmatched file,
    /// pastes an identifier next to a row, and the second pass reads it back.
    /// </summary>
    [Fact]
    public void An_identifier_typed_in_by_hand_is_read_back()
    {
        var rescued = Guid.Parse("28298e2c-4d70-3eed-a0f5-a3280c662b3d");
        var edited = SpreadsheetFile.Write(
        [
            new SpreadsheetRow { Artist = "Nas", Title = "Illmatic", Rating = 9, MusicBrainzId = rescued },
        ]);

        var row = Assert.Single(SpreadsheetFile.Read(edited));

        Assert.Equal(rescued, row.MusicBrainzId);
        // Only an identifier: the second pass looks the rest up rather than
        // asking the developer to type metadata.
        Assert.Null(row.Project);
    }

    [Fact]
    public void A_matched_row_survives_being_written_and_read_again()
    {
        var matched = new SpreadsheetRow
        {
            Artist = "Chance the Rapper",
            Title = "Acid Rap",
            Rating = 6,
            Notes = "Multi\nline",
            DateReviewed = new DateOnly(2026, 1, 2),
            OwnedPhysically = true,
            NeedsReduxReview = true,
        }.With(new Ambrosia.Api.Models.ProjectCandidate
        {
            MusicBrainzId = Guid.Parse("02a9a0f7-8945-436f-8eca-144f94de1518"),
            Artist = "Chance the Rapper",
            Title = "Acid Rap",
            PrimaryType = "Album",
            SecondaryTypes = ["Mixtape/Street"],
            FirstReleaseDate = "2013-04-30",
            Genres = ["hip hop"],
            Score = 100,
        });

        var read = Assert.Single(SpreadsheetFile.Read(SpreadsheetFile.Write([matched])));

        Assert.Equal(matched.MusicBrainzId, read.MusicBrainzId);
        Assert.Equal(matched.Project!.Title, read.Project!.Title);
        Assert.Equal(matched.Project.PrimaryType, read.Project.PrimaryType);
        Assert.Equal(matched.Project.SecondaryTypes, read.Project.SecondaryTypes);
        Assert.Equal(matched.Project.FirstReleaseDate, read.Project.FirstReleaseDate);
        Assert.Equal(matched.Project.Genres, read.Project.Genres);
        Assert.Equal("Multi\nline", read.Notes);
        Assert.True(read.OwnedPhysically);
        Assert.True(read.NeedsReduxReview);
    }
}
