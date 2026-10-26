using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace YPool.Data.Tests;

/// <summary>
/// A throw-away database per test class, created through <see cref="DataServiceCollectionExtensions.MigrateAsync"/>
/// and dropped afterwards. Tests are skipped when the provider's server is not reachable.
/// </summary>
public abstract class DatabaseFixture : IAsyncLifetime
{
    public abstract DatabaseProvider Provider { get; }

    public bool Available { get; private set; }

    public string SkipReason { get; private set; } = "";

    public string ConnectionString { get; private set; } = "";

    public string DatabaseName { get; } = $"ypool_test_{Guid.NewGuid().ToString("N")[..12]}";

    public bool ExistedBeforeMigrate { get; private set; }

    public IDbContextFactory<YPoolDbContext> Factory { get; private set; } = null!;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));

    public DatabaseSettings Settings => new(Provider, ConnectionString);

    /// <summary>The connection string of the test database, or null (with the reason) when the server is unreachable.</summary>
    protected abstract Task<(string? ConnectionString, string SkipReason)> PrepareAsync();

    public async Task InitializeAsync()
    {
        var (connectionString, reason) = await PrepareAsync();

        if (connectionString is null)
        {
            SkipReason = reason;
            return;
        }

        ConnectionString = connectionString;
        var options = new DbContextOptionsBuilder<YPoolDbContext>();
        DataServiceCollectionExtensions.Configure(options, Settings);
        Factory = new PooledDbContextFactory<YPoolDbContext>(options.Options);
        ExistedBeforeMigrate = await DatabaseExistsAsync();
        await DataServiceCollectionExtensions.MigrateAsync(Factory);
        Available = true;
    }

    public async Task<bool> DatabaseExistsAsync()
    {
        await using var database = await Factory.CreateDbContextAsync();
        return await database.GetService<IRelationalDatabaseCreator>().ExistsAsync();
    }

    public async Task DisposeAsync()
    {
        if (Available)
        {
            await DropAsync();
        }
    }

    protected virtual async Task DropAsync()
    {
        await using var database = await Factory.CreateDbContextAsync();
        await database.Database.EnsureDeletedAsync();
    }
}
