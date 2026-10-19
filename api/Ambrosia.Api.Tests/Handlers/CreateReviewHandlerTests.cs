using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Data;
using Ambrosia.Api.Features.Projects;
using Ambrosia.Api.Features.Reviews;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests.Handlers;

/// <summary>
/// The one handler ADR-0004's amendment allows a unit test for: it branches on
/// whether the Project is already stored, on whether the user has already
/// reviewed it, and on whether artwork could be fetched, and each branch returns
/// something a caller has to act on. Every other handler is one repository call
/// and a mapping, and the HTTP suite is where its behaviour is proven.
/// </summary>
public sealed class CreateReviewHandlerTests
{
    private static readonly Guid UserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);

    private static readonly Project Stored = FixtureData.Projects[0];

    private static readonly ProjectCandidate AlreadyStored = FakeCatalog.FixtureCandidates[0];

    private static readonly ProjectCandidate Fresh = FakeCatalog.Unreviewed;

    private static CreateReview AReviewOf(ProjectCandidate candidate, int rating = 8) => new(
        new PickedCandidate(
            candidate.MusicBrainzId,
            candidate.Artist,
            candidate.Title,
            candidate.PrimaryType,
            candidate.SecondaryTypes,
            candidate.FirstReleaseDate,
            candidate.Genres),
        rating,
        "Notes",
        "Highlights",
        "A friend",
        new DateOnly(2026, 3, 4),
        OwnedPhysically: true);

    private static (CreateReviewHandler Handler, FakeReviewRepository Reviews) Handler(
        ICoverArtSource? coverArt = null,
        params Review[] existingReviews)
    {
        var reviews = new FakeReviewRepository(existingReviews);
        var projects = new FakeProjectRepository([Stored]);
        var user = new ConfiguredCurrentUser(new AmbrosiaOptions { UserId = UserId });

        return (
            new CreateReviewHandler(
                reviews, projects, new FakeBacklogRepository([]), coverArt ?? new FakeCoverArtSource(), user),
            reviews);
    }

    [Fact]
    public async Task Record_a_review_against_the_project_already_stored()
    {
        var (handler, reviews) = Handler();

        var result = await handler.HandleAsync(AReviewOf(AlreadyStored), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(8, result.Value.Rating);
        // The stored row, not a second one made from the candidate.
        Assert.Equal(Stored.Id, result.Value.Project.Id);
        Assert.Single(reviews.Items);
    }

    /// <summary>
    /// A candidate nobody has saved becomes a Project as part of the same write:
    /// ADR-0007 allows a command exactly one, and a Project with no Review is
    /// not a state this application can reach.
    /// </summary>
    [Fact]
    public async Task Make_a_project_out_of_a_candidate_nobody_has_reviewed()
    {
        var art = new FakeCoverArtSource { Art = { [Fresh.MusicBrainzId] = "https://art.example/front.jpg" } };
        var (handler, reviews) = Handler(art);

        var result = await handler.HandleAsync(AReviewOf(Fresh), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Fresh.MusicBrainzId, result.Value.Project.MusicBrainzId);
        Assert.Equal(Fresh.Title, result.Value.Project.Title);
        Assert.Equal("https://art.example/front.jpg", result.Value.Project.CoverArtUrl);

        // One write, carrying the Project on the Review's navigation.
        var written = Assert.Single(reviews.Items);
        Assert.Equal(Fresh.MusicBrainzId, written.Project.MusicBrainzId);
    }

    [Fact]
    public async Task Record_a_review_when_no_artwork_could_be_fetched()
    {
        var (handler, _) = Handler(new FakeCoverArtSource { Failing = true });

        var result = await handler.HandleAsync(AReviewOf(Fresh), CancellationToken.None);

        // Artwork is decoration: an outage costs a grey tile, not the Review.
        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Project.CoverArtUrl);
    }

    [Fact]
    public async Task Name_the_existing_review_when_the_project_was_already_reviewed()
    {
        var existing = FixtureData.ReviewsFor(UserId)[0];
        var (handler, reviews) = Handler(coverArt: null, existing);

        var result = await handler.HandleAsync(AReviewOf(AlreadyStored), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Conflict, result.Error!.Type);
        // The payload is the whole reason this is a Result and not an
        // exception: it is what takes the reviewer to the Review they wrote.
        Assert.Equal(existing.Id, result.Error.Payload!["existingReviewId"]);
        Assert.Single(reviews.Items);
    }

    [Fact]
    public async Task Let_another_users_review_of_the_same_project_through()
    {
        var someoneElses = FixtureData.ReviewsFor(Guid.NewGuid())[0];
        var (handler, reviews) = Handler(coverArt: null, someoneElses);

        var result = await handler.HandleAsync(AReviewOf(AlreadyStored), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, reviews.Items.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Refuse_a_rating_outside_one_to_ten_and_write_nothing(int rating)
    {
        var (handler, reviews) = Handler();

        var result = await handler.HandleAsync(AReviewOf(AlreadyStored, rating), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.Empty(reviews.Items);
    }
}
