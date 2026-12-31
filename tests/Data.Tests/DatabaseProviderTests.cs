using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace YPool.Data.Tests;

/// <summary>Provider selection and per-provider migrations. None of these need a database server.</summary>
public sealed class DatabaseProviderTests
{
    [Theory]
    [InlineData("PostgreSql", DatabaseProvider.PostgreSql)]
    [InlineData("postgres", DatabaseProvider.PostgreSql)]
    [InlineData(" Npgsql ", DatabaseProvider.PostgreSql)]
    [InlineData("pg", DatabaseProvider.PostgreSql)]
    [InlineData("SqlServer", DatabaseProvider.SqlServer)]
    [InlineData("mssql", DatabaseProvider.SqlServer)]
    [InlineData("SQL-Server", DatabaseProvider.SqlServer)]
    [InlineData("sql server", DatabaseProvider.SqlServer)]
    [InlineData("SQLite", DatabaseProvider.Sqlite)]
    [InlineData("sqlite3", DatabaseProvider.Sqlite)]
    public void ProviderNamesParse(string name, DatabaseProvider expected)
    {
        Assert.True(DatabaseSettings.TryParseProvider(name, out var provider));
        Assert.Equal(expected, provider);
    }

    [Theory]
    [InlineData("mysql")]
    [InlineData("")]
    [InlineData(null)]
    public void UnknownProviderNamesDoNotParse(string? name) => Assert.False(DatabaseSettings.TryParseProvider(name, out _));

    [Fact]
    public void SettingsComeFromArgumentsThenConfigurationThenDefaults()
    {
        Assert.Equal(new DatabaseSettings(DatabaseProvider.PostgreSql, DatabaseSettings.DefaultConnectionString(DatabaseProvider.PostgreSql)),
            DatabaseSettings.Resolve(null));

        var configuration = BuildConfiguration(("Database:Provider", "sqlite"));
        var lite = DatabaseSettings.Resolve(configuration);
        Assert.Equal(DatabaseProvider.Sqlite, lite.Provider);
        Assert.EndsWith(Path.Combine("YPool", "ypool.db"), lite.ConnectionString);

        configuration = BuildConfiguration(("Database:Provider", "mssql"), ("ConnectionStrings:YPool", "Server=db;Database=pool"));
        Assert.Equal(new DatabaseSettings(DatabaseProvider.SqlServer, "Server=db;Database=pool"), DatabaseSettings.Resolve(configuration));
        Assert.Equal(new DatabaseSettings(DatabaseProvider.Sqlite, "Data Source=x.db"),
            DatabaseSettings.Resolve(configuration, DatabaseProvider.Sqlite, "Data Source=x.db"));

        // One connection string per provider: switching the provider picks the matching one; YPool overrides them all.
        configuration = BuildConfiguration(("Database:Provider", "Sqlite"), ("ConnectionStrings:PostgreSql", "Host=pg"), ("ConnectionStrings:Sqlite", "Data Source=s.db"));
        Assert.Equal(new DatabaseSettings(DatabaseProvider.Sqlite, "Data Source=s.db"), DatabaseSettings.Resolve(configuration));
        Assert.Equal(new DatabaseSettings(DatabaseProvider.PostgreSql, "Host=pg"), DatabaseSettings.Resolve(configuration, DatabaseProvider.PostgreSql));
        Assert.Equal(DatabaseSettings.DefaultConnectionString(DatabaseProvider.SqlServer),
            DatabaseSettings.Resolve(configuration, DatabaseProvider.SqlServer).ConnectionString);
        configuration = BuildConfiguration(("Database:Provider", "Sqlite"), ("ConnectionStrings:Sqlite", "Data Source=s.db"), ("ConnectionStrings:YPool", "Data Source=y.db"));
        Assert.Equal("Data Source=y.db", DatabaseSettings.Resolve(configuration).ConnectionString);

        var exception = Assert.Throws<InvalidOperationException>(() => DatabaseSettings.Resolve(BuildConfiguration(("Database:Provider", "mysql"))));
        Assert.Contains("mysql", exception.Message);
    }

    [Theory]
    [InlineData(DatabaseProvider.PostgreSql)]
    [InlineData(DatabaseProvider.SqlServer)]
    [InlineData(DatabaseProvider.Sqlite)]
    public void EachProviderHasMigrationsMatchingTheModel(DatabaseProvider provider)
    {
        // Fails when an entity changes and the migration was added for only some providers.
        var options = new DbContextOptionsBuilder<YPoolDbContext>();
        DataServiceCollectionExtensions.Configure(options, new DatabaseSettings(provider, DatabaseSettings.DefaultConnectionString(provider)));
        using var database = new YPoolDbContext(options.Options);
        var assembly = DatabaseSettings.MigrationsAssembly(provider);
        Assert.Contains(database.Database.GetMigrations(), migration => migration.EndsWith("_InitialCreate", StringComparison.Ordinal));

        // Every migration (and the model snapshot) is in the provider's Migrations namespace, where EF looks.
        var directory = Path.Combine(RepositoryRoot(), "src", assembly["YPool.".Length..], "Migrations");
        Assert.NotEmpty(Directory.GetFiles(directory, "*.cs"));
        Assert.All(Directory.GetFiles(directory, "*.cs"), file => Assert.Contains($"namespace {assembly}.Migrations", File.ReadAllText(file), StringComparison.Ordinal));
        Assert.False(database.Database.HasPendingModelChanges(), $"{provider}: run dotnet ef migrations add for every provider (see README).");
    }

    [Fact]
    public void DescriptionsLeaveOutPasswords()
    {
        var postgresDescription = DataServiceCollectionExtensions.Describe(new DatabaseSettings(DatabaseProvider.PostgreSql,
            "Host=db.local;Port=5433;Database=pool;Username=u;Password=secret"));
        Assert.Equal("PostgreSQL database pool on db.local:5433", postgresDescription);
        var sql = DataServiceCollectionExtensions.Describe(new DatabaseSettings(DatabaseProvider.SqlServer,
            "Server=tcp:sql1,1433;Database=pool;User Id=sa;Password=secret"));
        Assert.Equal("SQL Server database pool on tcp:sql1,1433", sql);
        var lite = DataServiceCollectionExtensions.Describe(new DatabaseSettings(DatabaseProvider.Sqlite, "Data Source=pool.db"));
        Assert.Equal($"SQLite database {Path.GetFullPath("pool.db")}", lite);
    }

    [Fact]
    public async Task TheHostedInitializerCreatesASqliteDatabaseFromConfiguration()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ypool-tests", Guid.NewGuid().ToString("N")[..12], "nested");
        var file = Path.Combine(folder, "ypool.db");
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Provider"] = "Sqlite",
            ["ConnectionStrings:YPool"] = $"Data Source={file}",
        });
        builder.Services.AddYPoolData();

        using (var host = builder.Build())
        {
            await host.StartAsync();
            Assert.True(File.Exists(file));
            var accounts = host.Services.GetRequiredService<AccountService>();
            Assert.Equal(AccountResult.Ok, (await accounts.RegisterAsync("gina", "cue-tip-0", "127.0.0.1")).Result);
            var rooms = await host.Services.GetRequiredService<PoolStore>().LoadRoomsAsync();
            Assert.Equal(RoomSeed.Count, rooms.Count);

            var factory = host.Services.GetRequiredService<IDbContextFactory<YPoolDbContext>>();
            await using var database = await factory.CreateDbContextAsync();
            var mode = await database.Database.SqlQueryRaw<string>("SELECT journal_mode AS Value FROM pragma_journal_mode").SingleAsync();
            Assert.Equal("wal", mode);
            await host.StopAsync();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "YPool.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("The repository root (YPool.slnx) is not above the test output.");
    }

    private static IConfiguration BuildConfiguration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(entry => KeyValuePair.Create(entry.Key, (string?)entry.Value))).Build();
}
