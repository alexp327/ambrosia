using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ambrosia.Api.Data;

/// <summary>
/// Used only by `dotnet ef` when scaffolding migrations. It exists so tooling
/// never needs the runtime's required configuration — a design-time command
/// should not demand a real connection string or user UUID.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AmbrosiaDbContext>
{
    public AmbrosiaDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AmbrosiaDbContext>()
            .UseNpgsql("Host=localhost;Database=ambrosia;Username=postgres;Password=postgres")
            .Options;

        return new AmbrosiaDbContext(options);
    }
}
