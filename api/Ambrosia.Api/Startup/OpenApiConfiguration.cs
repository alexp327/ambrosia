using Microsoft.OpenApi;

namespace Ambrosia.Api.Startup;

/// <summary>
/// How the published contract is described. The document is generated from the
/// mapped routes, so this only corrects what the generator infers.
/// </summary>
public static class OpenApiConfiguration
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddAmbrosiaOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options => options
            .AddDocumentTransformer((document, _, _) =>
            {
                // Every operation in the document needs a signed-in User; only
                // health, which is not in it, answers without a token.
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                };
                document.Security =
                [
                    new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(BearerScheme, document)] = [] },
                ];

                return Task.CompletedTask;
            })
            .AddSchemaTransformer((schema, _, _) =>
            {
                // ASP.NET describes a number as "number or string", because
                // System.Text.Json will read one out of a string. Nothing this API
                // sends is a numeric string, and leaving it would generate
                // `number | string` in TypeScript — narrowing at every call site,
                // to rule out a value the API never sends.
                const JsonSchemaType Numeric = JsonSchemaType.Integer | JsonSchemaType.Number;
                if (schema.Type is { } type && (type & Numeric) != 0 && type.HasFlag(JsonSchemaType.String))
                {
                    schema.Type = type & ~JsonSchemaType.String;
                    schema.Pattern = null;
                }

                return Task.CompletedTask;
            }));
}
