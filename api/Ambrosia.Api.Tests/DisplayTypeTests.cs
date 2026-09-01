using Ambrosia.Api.Projects;

namespace Ambrosia.Api.Tests;

/// <summary>
/// A pure function over stored values, covered directly: its input
/// combinations are cheap to enumerate here and awkward to set up through
/// HTTP, where each case costs a Project, a Review and a request. The three
/// combinations the spec names are covered through the API as well. ADR-0005.
/// </summary>
public sealed class DisplayTypeTests
{
    [Fact]
    public void An_album_with_no_secondary_types_displays_as_album() =>
        Assert.Equal("Album", DisplayType.For("Album", []));

    [Fact]
    public void An_ep_displays_as_ep() =>
        Assert.Equal("EP", DisplayType.For("EP", []));

    [Fact]
    public void An_album_with_a_mixtape_secondary_type_displays_as_mixtape() =>
        Assert.Equal("Mixtape", DisplayType.For("Album", ["Mixtape/Street"]));

    [Fact]
    public void Mixtape_wins_however_many_other_secondary_types_there_are() =>
        Assert.Equal("Mixtape", DisplayType.For("Album", ["Live", "Mixtape/Street", "Compilation"]));

    [Fact]
    public void Secondary_types_that_are_not_mixtape_leave_the_primary_type_alone() =>
        Assert.Equal("Album", DisplayType.For("Album", ["Live", "Compilation"]));

    [Fact]
    public void The_mixtape_classification_is_matched_whatever_its_casing() =>
        Assert.Equal("Mixtape", DisplayType.For("Album", ["mixtape/street"]));

    // The reviewer's word for it is not MusicBrainz's, and only MusicBrainz's
    // value is ever stored.
    [Fact]
    public void The_reviewers_own_word_is_not_the_stored_classification() =>
        Assert.Equal("Album", DisplayType.For("Album", ["Mixtape"]));

    [Fact]
    public void A_release_group_with_no_primary_type_displays_as_nothing() =>
        Assert.Null(DisplayType.For(null, []));
}
