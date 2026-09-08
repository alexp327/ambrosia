using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Ambrosia.Api.Data;
using Ambrosia.Api.Features.Reviews;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;

namespace Ambrosia.Api.Tests.Handlers;

/// <summary>
/// The one handler ADR-0004's amendment allows a unit test for: it branches on
/// whether the Project exists and on whether the user has already reviewed it,
/// and each branch returns something a caller has to act on. Every other
/// handler is one repository call and a mapping, and the HTTP suite is where
/// its behaviour is proven.
/// </summary>
public sealed class CreateReviewHandlerTests
{
    private static readonly Guid UserId = Guid.Parse(AmbrosiaApiFactory.DefaultUserId);

    private static readonly Project Reviewable = FixtureData.Projects[0];

    private static CreateReview AReviewOf(Guid projectId, int rating = 8) => new(
        projectId,
        rating,
        "Notes",
        "Highlights",
        "A friend",
        new DateOnly(2026, 3, 4),
        OwnsVinyl: true,
        NeedsReduxReview: false);

    private static (CreateReviewHandler Handler, FakeReviewRepository Reviews) Handler(
        params Review[] existingReviews)
    {
        var reviews = new FakeReviewRepository(existingReviews);
        var projects = new FakeProjectRepository([Reviewable]);
        var options = new AmbrosiaOptions { UserId = UserId };

        return (new CreateReviewHandler(reviews, projects, options), reviews);
    }

    [Fact]
    public async Task Record_a_review_of_a_project_that_exists()
    {
        var (handler, reviews) = Handler();

        var result = await handler.HandleAsync(AReviewOf(Reviewable.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(8, result.Value.Rating);
        Assert.Equal(Reviewable.Title, result.Value.Project.Title);
        Assert.Single(reviews.Items);
    }

    [Fact]
    public async Task Refuse_a_review_of_a_project_that_does_not_exist()
    {
        var (handler, reviews) = Handler();

        var result = await handler.HandleAsync(AReviewOf(Guid.NewGuid()), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.Empty(reviews.Items);
    }

    [Fact]
    public async Task Name_the_existing_review_when_the_project_was_already_reviewed()
    {
        var existing = FixtureData.ReviewsFor(UserId)[0];
        var (handler, reviews) = Handler(existing);

        var result = await handler.HandleAsync(AReviewOf(Reviewable.Id), CancellationToken.None);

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
        var (handler, reviews) = Handler(someoneElses);

        var result = await handler.HandleAsync(AReviewOf(Reviewable.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, reviews.Items.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Refuse_a_rating_outside_one_to_ten_and_write_nothing(int rating)
    {
        var (handler, reviews) = Handler();

        var result = await handler.HandleAsync(
            AReviewOf(Reviewable.Id, rating), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.Empty(reviews.Items);
    }
}
