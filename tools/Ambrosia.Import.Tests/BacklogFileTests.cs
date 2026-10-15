using Ambrosia.Api.Models;
using Ambrosia.Import;

namespace Ambrosia.Import.Tests;

/// <summary>
/// The backlog files, as the reviews files are tested next door: a "Need to
/// Listen to" export is read as Backlog rows, and a file the developer edits by
/// hand comes back with what they typed.
/// </summary>
public sealed class BacklogFileTests
{
    [Fact]
    public void An_exported_need_to_listen_to_sheet_is_read_as_backlog_rows()
    {
        var rows = BacklogFile.Read(
            """
            Artist,Title,Type,Genre,Year,Date Released,Priority,Recommender,Date Recommended
            Nas,Illmatic,Album,Hip Hop,1994,4/19/1994,High,"A friend, from work",3/1/2026
            """);

        var row = Assert.Single(rows);
        Assert.Equal("Nas", row.Artist);
        Assert.Equal("Illmatic", row.Title);
        Assert.Equal("A friend, from work", row.Recommender);
        Assert.True(row.Priority);
        // Month first, as the sheet writes it: the first of March, not the third
        // of January.
        Assert.Equal(new DateOnly(2026, 3, 1), Date(row.DateRecommended));
        Assert.Null(row.MusicBrainzId);
        Assert.Null(row.Project);
    }

    [Theory]
    [InlineData("High", true)]
    [InlineData("high", true)]
    [InlineData(" HIGH ", true)]
    [InlineData("Low", false)]
    [InlineData("", false)]
    [InlineData("yes", false)]
    public void Only_high_is_priority(string priority, bool expected)
    {
        var rows = BacklogFile.Read(
            $"""
            artist,title,priority
            Nas,Illmatic,"{priority}"
            """);

        Assert.Equal(expected, Assert.Single(rows).Priority);
    }

    [Theory]
    [InlineData("3/1/2026", 2026, 3, 1)]
    [InlineData("03/01/2026", 2026, 3, 1)]
    [InlineData("12/25/2025", 2025, 12, 25)]
    [InlineData("2026-03-01", 2026, 3, 1)]
    public void A_date_recommended_is_month_first_or_iso(string typed, int year, int month, int day)
    {
        Assert.Equal(new DateOnly(year, month, day), Date(typed));
    }

    [Fact]
    public void A_blank_date_recommended_is_none()
    {
        Assert.True(BacklogFile.TryReadDateRecommended(string.Empty, out var date));
        Assert.Null(date);
    }

    /// <summary>
    /// Never day-first: 25/12/2025 is no month-first date, so it is not quietly
    /// read as Christmas.
    /// </summary>
    [Theory]
    [InlineData("25/12/2025")]
    [InlineData("last spring")]
    [InlineData("2026-13-01")]
    public void A_date_recommended_no_format_explains_is_unreadable(string typed)
    {
        Assert.False(BacklogFile.TryReadDateRecommended(typed, out _));
    }

    [Fact]
    public void Type_genre_year_and_date_released_are_not_carried()
    {
        var written = BacklogFile.Write(BacklogFile.Read(
            """
            Artist,Title,Type,Genre,Year,Date Released
            Nas,Illmatic,Album,Hip Hop,1994,4/19/1994
            """));

        Assert.DoesNotContain("Hip Hop", written);
        Assert.DoesNotContain("1994", written);
    }

    [Fact]
    public void An_identifier_typed_in_by_hand_is_read_back()
    {
        var rescued = Guid.Parse("28298e2c-4d70-3eed-a0f5-a3280c662b3d");
        var edited = BacklogFile.Write([new BacklogRow { Artist = "Nas", Title = "Illmatic", MusicBrainzId = rescued }]);

        var row = Assert.Single(BacklogFile.Read(edited));

        Assert.Equal(rescued, row.MusicBrainzId);
        Assert.Null(row.Project);
    }

    /// <summary>
    /// The round trip the developer relies on: match writes the file, they edit
    /// it, and import reads back everything the sheet said — including a date
    /// nobody could read, which the import then reports rather than drops.
    /// </summary>
    [Fact]
    public void A_matched_row_survives_being_written_and_read_again()
    {
        var matched = new BacklogRow
        {
            Artist = "Chance the Rapper",
            Title = "Acid Rap",
            Recommender = "new release",
            Priority = true,
            DateRecommended = "3/1/2026",
        }.With(new ProjectCandidate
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
        var unreadable = new BacklogRow { Artist = "Nas", Title = "Illmatic", DateRecommended = "last spring" };

        var read = BacklogFile.Read(BacklogFile.Write([matched, unreadable]));

        Assert.Equal(2, read.Count);
        Assert.Equal("new release", read[0].Recommender);
        Assert.True(read[0].Priority);
        Assert.Equal(new DateOnly(2026, 3, 1), Date(read[0].DateRecommended));
        Assert.Equal(matched.MusicBrainzId, read[0].MusicBrainzId);
        Assert.Equal(matched.Project!.Title, read[0].Project!.Title);
        Assert.Equal(matched.Project.SecondaryTypes, read[0].Project!.SecondaryTypes);
        Assert.Equal(matched.Project.Genres, read[0].Project!.Genres);
        Assert.False(read[1].Priority);
        Assert.Equal("last spring", read[1].DateRecommended);
    }

    [Fact]
    public void The_written_headers_are_the_backlog_columns()
    {
        var header = BacklogFile.Write([]).Split('\n')[0].Trim();

        Assert.Equal(
            "\"artist\",\"title\",\"recommender\",\"priority\",\"date recommended\",\"musicbrainz id\","
            + "\"matched artist\",\"matched title\",\"primary type\",\"secondary types\","
            + "\"first release date\",\"genres\",\"candidates\"",
            header);
    }

    private static DateOnly? Date(string typed)
    {
        Assert.True(BacklogFile.TryReadDateRecommended(typed, out var date));
        return date;
    }
}
