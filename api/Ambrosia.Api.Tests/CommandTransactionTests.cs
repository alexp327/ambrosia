using Ambrosia.Api.Abstractions;
using Ambrosia.Api.Data;
using Ambrosia.Api.Models;
using Ambrosia.Api.Tests.Harness;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ambrosia.Api.Tests;

/// <summary>
/// Every command is one transaction, so a command that writes and then fails
/// leaves nothing behind. HTTP cannot make a real use case fail between its
/// writes, so this dispatches one that does on purpose. ADR-0007.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class CommandTransactionTests(PostgresFixture postgres) : IDisposable
{
    private readonly List<IDisposable> _disposables = [];

    [Fact]
    public async Task Keep_what_a_command_wrote_when_it_succeeds()
    {
        var services = await ServicesAsync();

        var result = await DispatchAsync(services, new StoreAProjectThen(Outcome.Succeed));

        Assert.True(result.IsSuccess);
        Assert.True(await StoredAsync(services));
    }

    [Fact]
    public async Task Undo_what_a_command_wrote_when_it_then_fails()
    {
        var services = await ServicesAsync();

        var result = await DispatchAsync(services, new StoreAProjectThen(Outcome.Fail));

        Assert.False(result.IsSuccess);
        Assert.False(await StoredAsync(services));
    }

    [Fact]
    public async Task Undo_what_a_command_wrote_when_it_then_throws()
    {
        var services = await ServicesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => DispatchAsync(services, new StoreAProjectThen(Outcome.Throw)));

        Assert.False(await StoredAsync(services));
    }

    private static async Task<Result<Nothing>> DispatchAsync(IServiceProvider services, StoreAProjectThen command)
    {
        using var scope = services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .SendAsync(command, CancellationToken.None);
    }

    private static async Task<bool> StoredAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AmbrosiaDbContext>().Set<Project>()
            .AnyAsync(p => p.MusicBrainzId == FakeCatalog.Unreviewed.MusicBrainzId);
    }

    private async Task<IServiceProvider> ServicesAsync()
    {
        var connectionString = await postgres.CreateMigratedDatabaseAsync();
        var factory = new AmbrosiaApiFactory(connectionString);
        var withHandler = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IHandler<StoreAProjectThen, Nothing>, StoreAProjectThenHandler>()));
        _disposables.Add(withHandler);
        _disposables.Add(factory);
        return withHandler.Services;
    }

    public void Dispose()
    {
        foreach (var disposable in _disposables)
        {
            disposable.Dispose();
        }
    }

    public enum Outcome
    {
        Succeed,
        Fail,
        Throw,
    }

    public sealed record StoreAProjectThen(Outcome Outcome) : ICommand<Nothing>;

    public sealed class StoreAProjectThenHandler(IProjectRepository projects)
        : IHandler<StoreAProjectThen, Nothing>
    {
        public async Task<Result<Nothing>> HandleAsync(
            StoreAProjectThen request,
            CancellationToken cancellationToken)
        {
            await projects.AddAsync(Project.From(FakeCatalog.Unreviewed, null), cancellationToken);

            return request.Outcome switch
            {
                Outcome.Succeed => Nothing.Value,
                Outcome.Fail => Error.Conflict("test.failed", "Failed after writing."),
                _ => throw new InvalidOperationException("Threw after writing."),
            };
        }
    }
}
