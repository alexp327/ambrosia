using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace Ambrosia.Api.Listing;

public static class ListParameters
{
    /// <summary>
    /// The query string exactly as it came, every value of every parameter, so
    /// the list's vocabulary can refuse what it does not understand.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> From(IQueryCollection query) =>
        query.ToDictionary(
            parameter => parameter.Key,
            parameter => parameter.Value.Select(value => value ?? string.Empty).ToArray());

    /// <summary>
    /// A list's query string is read raw, so an unknown parameter can be
    /// refused, which leaves nothing for the generator to see. Declared from
    /// the list's vocabulary so the contract still names them, and cannot name
    /// any the list does not take.
    /// </summary>
    public static RouteHandlerBuilder WithListParameters<T>(this RouteHandlerBuilder route, ListVocabulary<T> vocabulary) =>
        route.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            operation.Parameters ??= [];

            foreach (var filter in vocabulary.Filters)
            {
                operation.Parameters.Add(Parameter(filter.Name, filter.Description));
            }

            operation.Parameters.Add(Parameter(ListVocabulary<T>.SortParameter, vocabulary.SortDescription));

            if (vocabulary.Paged)
            {
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = ListVocabulary<T>.PageParameter,
                    In = ParameterLocation.Query,
                    Description = ListVocabulary<T>.PageDescription,
                    Required = true,
                    Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1" },
                });
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = ListVocabulary<T>.SizeParameter,
                    In = ParameterLocation.Query,
                    Description = ListVocabulary<T>.SizeDescription,
                    Required = true,
                    Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.Integer,
                        Enum = [.. ListVocabulary<T>.PageSizes.Select(size => (JsonNode)size)],
                    },
                });
            }

            return Task.CompletedTask;
        });

    /// <summary>
    /// As <see cref="WithListParameters{T}"/>, for a route that takes the
    /// list's filters and no sort, plus any parameters of its own.
    /// </summary>
    public static RouteHandlerBuilder WithListFilters<T>(
        this RouteHandlerBuilder route,
        ListVocabulary<T> vocabulary,
        params (string Name, string Description)[] own) =>
        route.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            operation.Parameters ??= [];

            foreach (var filter in vocabulary.Filters)
            {
                operation.Parameters.Add(Parameter(filter.Name, filter.Description));
            }

            foreach (var (name, description) in own)
            {
                operation.Parameters.Add(Parameter(name, description));
            }

            return Task.CompletedTask;
        });

    private static OpenApiParameter Parameter(string name, string description) => new()
    {
        Name = name,
        In = ParameterLocation.Query,
        Description = description,
        Schema = new OpenApiSchema { Type = JsonSchemaType.String },
    };
}
