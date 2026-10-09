using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Dispatch;
using Microsoft.OpenApi;

namespace Ambrosia.Api.Features.Reviews;

/// <summary>
/// The REST surface over Reviews. Every route is one dispatch and one mapping;
/// nothing decides anything here, because a slice that keeps logic in its
/// endpoint file is the asymmetry ADR-0006 exists to prevent.
///
/// Errors are uniform ProblemDetails and so are not declared per endpoint.
/// </summary>
public static class ReviewEndpoints
{
    public static void MapReviewEndpoints(this WebApplication app)
    {
        app.MapGet("/api/reviews", async (
                HttpRequest http,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var parameters = http.Query.ToDictionary(
                    parameter => parameter.Key,
                    parameter => parameter.Value.Select(value => value ?? string.Empty).ToArray());

                var result = await dispatcher.SendAsync(new ListReviews(parameters), cancellationToken);

                return result.ToHttp(reviews => Results.Ok(reviews));
            })
            .WithName("ListReviews")
            .Produces<IReadOnlyList<ReviewResponse>>()
            // The query string is read raw, so an unknown parameter can be
            // refused, which leaves nothing for the generator to see. Declared
            // here so the contract still names them.
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                operation.Parameters ??= [];
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "rating",
                    In = ParameterLocation.Query,
                    Description = "Exact ratings (9,10) or a range (7.., ..6, 4..6); a leading ! means \"is not\".",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "artist",
                    In = ParameterLocation.Query,
                    Description = "Exact credited artists, comma-separated; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a name.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "recommender",
                    In = ParameterLocation.Query,
                    Description = "Exact recommenders, comma-separated, an empty one meaning none; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a value.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "type",
                    In = ParameterLocation.Query,
                    Description = "Exact display types (Mixtape, not Mixtape/Street), comma-separated; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in a type.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "title",
                    In = ParameterLocation.Query,
                    Description = "Part of the title, ignoring case; a leading ! means \"is not\". \\ escapes a comma, ! or \\ in it.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "released",
                    In = ParameterLocation.Query,
                    Description = "A range of first-release years, each end included: 1990.., ..1999 or 1990..1999.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "reviewed",
                    In = ParameterLocation.Query,
                    Description = "A range of dates reviewed, YYYY-MM-DD, each end included: 2026-01-01.., ..2026-03-31 or 2026-01-01..2026-03-31.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "ownedPhysically",
                    In = ParameterLocation.Query,
                    Description = "yes or no: whether the Project is owned in any physical format.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "redux",
                    In = ParameterLocation.Query,
                    Description = "yes or no: whether the Review is flagged for a Redux Review.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "q",
                    In = ParameterLocation.Query,
                    Description = "Part of the artist or the title, ignoring case, taken as typed, with no spaces either side.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = "sort",
                    In = ParameterLocation.Query,
                    Description = "One key, reviewed, rating, artist, recommender, type, title, released, ownedPhysically or redux, ascending; a leading - means descending. Yes is higher than no. Defaults to -reviewed.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });

                return Task.CompletedTask;
            });

        app.MapGet("/api/reviews/picker-values", async (
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new ListPickerValues(), cancellationToken);

                return result.ToHttp(values => Results.Ok(values));
            })
            .WithName("ListPickerValues")
            .Produces<PickerValuesResponse>();

        app.MapGet("/api/reviews/{id:guid}", async (
                Guid id,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new GetReview(id), cancellationToken);

                return result.ToHttp(review => Results.Ok(review));
            })
            .WithName("GetReview")
            .Produces<ReviewResponse>();

        app.MapPost("/api/reviews", async (
                CreateReview request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(request, cancellationToken);

                return result.ToHttp(review =>
                    Results.Created($"/api/reviews/{review.Id}", review));
            })
            .WithName("CreateReview")
            .Produces<ReviewResponse>(StatusCodes.Status201Created);

        app.MapPatch("/api/reviews/{id:guid}", async (
                Guid id,
                UpdateReviewRequest body,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(body.For(id), cancellationToken);

                return result.ToHttp(review => Results.Ok(review));
            })
            .WithName("UpdateReview")
            .Produces<ReviewResponse>();

        app.MapDelete("/api/reviews/{id:guid}", async (
                Guid id,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var result = await dispatcher.SendAsync(new DeleteReview(id), cancellationToken);

                return result.ToHttp(_ => Results.NoContent());
            })
            .WithName("DeleteReview")
            .Produces(StatusCodes.Status204NoContent);
    }
}
