using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// Mints the bearer tokens the suite signs in with. The test host trusts
/// <see cref="SigningKey"/> in place of the identity provider's published keys,
/// so every request still goes through the real bearer pipeline: issuer,
/// lifetime and signature are all checked, only the key is ours.
/// </summary>
public static class TestTokens
{
    public const string Issuer = "https://clerk.ambrosia.test";

    public static readonly SecurityKey SigningKey = NewKey("ambrosia-test");

    /// <summary>A key the test host has never heard of, for the wrongly signed case.</summary>
    public static readonly SecurityKey StrangerKey = NewKey("stranger");

    public static string For(
        string clerkUserId,
        DateTimeOffset? expires = null,
        SecurityKey? key = null,
        string issuer = Issuer,
        string? email = null)
    {
        var expiry = expires ?? DateTimeOffset.UtcNow.AddMinutes(5);

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, clerkUserId),
                .. email is null ? Array.Empty<Claim>() : [new Claim(JwtRegisteredClaimNames.Email, email)],
            ]),
            // Backdated, so an already expired token still has a valid shape.
            IssuedAt = expiry.AddMinutes(-10).UtcDateTime,
            NotBefore = expiry.AddMinutes(-10).UtcDateTime,
            Expires = expiry.UtcDateTime,
            SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.RsaSha256),
        });
    }

    private static RsaSecurityKey NewKey(string keyId) => new(RSA.Create(2048)) { KeyId = keyId };
}
