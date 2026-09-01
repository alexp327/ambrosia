using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ambrosia.Api.Tests.Harness;

/// <summary>
/// Boots the real application in-process and exercises it over real HTTP. This
/// is the only test seam in the codebase: nothing below HTTP is reached into.
/// </summary>
public sealed class AmbrosiaApiFactory(string? connectionString, string? userId) : WebApplicationFactory<Program>
{
    public static readonly string DefaultUserId = "3f1c1c0e-9d3a-4a5f-9a0f-9c3f5b1c2d44";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Ambrosia", connectionString);
        builder.UseSetting("Ambrosia:UserId", userId);
        builder.UseEnvironment("Testing");
    }
}
