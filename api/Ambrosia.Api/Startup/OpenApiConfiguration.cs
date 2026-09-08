using Microsoft.OpenApi;

namespace Ambrosia.Api.Startup;

/// <summary>
/// How the published contract is described. The document is generated from the
/// mapped routes, so this only corrects what the generator infers.
/// </summary>
public static class OpenApiConfiguration
{
    public static IServiceCollection AddAmbrosiaOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options => options.AddSchemaTransformer((schema, _, _) =>
        {
            // ASP.NET describes an integer as "integer or string", because
            // System.Text.Json will read one out of a string. Nothing this API
            // sends is a numeric string, and leaving it would generate
            // `number | string` in TypeScript — narrowing at every call site,
            // to rule out a value the API never sends.
            if (schema.Type == (JsonSchemaType.Integer | JsonSchemaType.String))
            {
                schema.Type = JsonSchemaType.Integer;
                schema.Pattern = null;
            }

            return Task.CompletedTask;
        }));
}
