using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Configuration;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Ambrosia.Api.Startup;

/// <summary>
/// The API trusts nobody without a token, whatever network it sits on. Tokens
/// are standard JWTs, validated against the configured authority's published
/// keys; nothing here knows the authority is Clerk. ADR-0014.
/// </summary>
public static class Authentication
{
    public static IServiceCollection AddAmbrosiaAuthentication(this IServiceCollection services, AuthOptions options)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(bearer =>
            {
                bearer.Authority = options.Authority;
                // `sub` stays `sub`: it is the Clerk ID, and nothing here wants
                // it renamed to a SOAP-era claim type.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters.ValidIssuer = options.Authority;
                // Clerk's session tokens carry no audience; issuer, signature
                // and lifetime are what bind them to this instance.
                bearer.TokenValidationParameters.ValidateAudience = false;
            });

        // Every endpoint requires a signed-in User unless it says otherwise,
        // so a new endpoint is private by default. Only health opts out.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddScoped<SignedInUser>();
        services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<SignedInUser>());

        return services;
    }

    /// <summary>
    /// Authentication, then authorization, then the User the token names, so
    /// a handler only ever runs with its <see cref="ICurrentUser"/> resolved.
    /// </summary>
    public static IApplicationBuilder UseAmbrosiaAuthentication(this IApplicationBuilder app) =>
        app.UseAuthentication()
            .UseAuthorization()
            .UseMiddleware<SignedInUserResolution>();
}
