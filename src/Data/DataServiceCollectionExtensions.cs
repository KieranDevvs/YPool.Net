using System;
using System.Data.Common;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace YPool.Data;

public static class DataServiceCollectionExtensions
{
    /// <summary>Default PostgreSQL connection string (a local install with user and password <c>postgres</c>).</summary>
    public static readonly string DefaultConnectionString = DatabaseSettings.DefaultConnectionString(DatabaseProvider.PostgreSql);

    /// <summary>Name of the connection string in configuration (<c>ConnectionStrings:YPool</c>).</summary>
    public const string ConnectionStringName = DatabaseSettings.ConnectionStringName;

    /// <summary>Name of the EF Core migrations history table (the same on every provider).</summary>
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>
    /// Registers the database: a pooled <see cref="YPoolDbContext"/> factory, the account service, the pool store,
    /// and a hosted service that creates the database if it does not exist, applies migrations and seeds the rooms
    /// before any later hosted service starts. Register this before the services that use the database.
    /// <para>The provider is <paramref name="provider"/> if given, else <c>Database:Provider</c> (PostgreSql,
    /// SqlServer or Sqlite), else PostgreSQL. The connection string is <paramref name="connectionString"/> if
    /// given, else <c>ConnectionStrings:YPool</c>, else the provider's own entry (<c>ConnectionStrings:Sqlite</c> and so
    /// on), else the provider's default
    /// (<see cref="DatabaseSettings.DefaultConnectionString"/>). Configuration is read when the database is first
    /// used.</para>
    /// </summary>
    public static IServiceCollection AddYPoolData(this IServiceCollection services, string? connectionString = null,
        DatabaseProvider? provider = null)
    {
        services.TryAddSingleton(serviceProvider => DatabaseSettings.Resolve(serviceProvider.GetService<IConfiguration>(), provider, connectionString));
        services.AddPooledDbContextFactory<YPoolDbContext>((serviceProvider, options) =>
            Configure(options, serviceProvider.GetRequiredService<DatabaseSettings>()));
        services.AddSingleton<AccountService>();
        services.AddSingleton<PoolStore>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddHostedService<DatabaseInitializer>();

        return services;
    }

    /// <summary>Configures <paramref name="options"/> for a PostgreSQL database.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString) =>
        Configure(options, new DatabaseSettings(DatabaseProvider.PostgreSql, connectionString));

    /// <summary>Configures <paramref name="options"/> for the given provider, its migrations and the room seed.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, DatabaseSettings settings)
    {
        var migrations = DatabaseSettings.MigrationsAssembly(settings.Provider);

        switch (settings.Provider)
        {
            case DatabaseProvider.PostgreSql:
                options.UseNpgsql(settings.ConnectionString, npgsqlOptions => npgsqlOptions.MigrationsHistoryTable(MigrationsHistoryTable).MigrationsAssembly(migrations));
                break;
            case DatabaseProvider.SqlServer:
                options.UseSqlServer(settings.ConnectionString, sqlServerOptions => sqlServerOptions.MigrationsHistoryTable(MigrationsHistoryTable).MigrationsAssembly(migrations));
                break;
            case DatabaseProvider.Sqlite:
                options.UseSqlite(settings.ConnectionString, sqliteOptions => sqliteOptions.MigrationsHistoryTable(MigrationsHistoryTable).MigrationsAssembly(migrations));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(settings), settings.Provider, "Unknown database provider");
        }

        return options
            .UseSeeding((context, _) => RoomSeed.Seed(context))
            .UseAsyncSeeding((context, _, cancellationToken) => RoomSeed.SeedAsync(context, cancellationToken));
    }

    /// <summary>Creates the database if needed, migrates it and seeds it.</summary>
    public static async Task MigrateAsync(IDbContextFactory<YPoolDbContext> factory, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var database = await factory.CreateDbContextAsync(cancellationToken);

                if (database.Database.IsSqlite())
                {
                    CreateSqliteDirectory(database.Database.GetConnectionString());
                }

                await database.Database.MigrateAsync(cancellationToken);

                if (database.Database.IsSqlite())
                {
                    // Write-ahead logging lets readers carry on while a write is in progress. The mode is stored in the file.
                    await database.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
                }

                return;
            }
            catch (DbException exception) when (IsDuplicateDatabase(exception) && attempt < 3)
            {
                // Another process (a second server on the same database) created it first.
                await Task.Delay(500, cancellationToken);
            }
        }
    }

    private static bool IsDuplicateDatabase(DbException exception) => exception switch
    {
        PostgresException postgres => postgres.SqlState == PostgresErrorCodes.DuplicateDatabase,
        SqlException sql => sql.Number == 1801, // Database '...' already exists.
        _ => false,
    };

    /// <summary>SQLite creates the file but not its folder.</summary>
    private static void CreateSqliteDirectory(string? connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var source = builder.DataSource;

        if (string.IsNullOrEmpty(source) || source == ":memory:" || builder.Mode == SqliteOpenMode.Memory
            || source.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(source));

        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    /// <summary>The provider and target database, without credentials, for log messages.</summary>
    public static string Describe(DatabaseSettings settings)
    {
        try
        {
            switch (settings.Provider)
            {
                case DatabaseProvider.PostgreSql:
                    var postgres = new NpgsqlConnectionStringBuilder(settings.ConnectionString);
                    return $"PostgreSQL database {postgres.Database} on {postgres.Host}:{postgres.Port}";
                case DatabaseProvider.SqlServer:
                    var sql = new SqlConnectionStringBuilder(settings.ConnectionString);
                    return $"SQL Server database {sql.InitialCatalog} on {sql.DataSource}";
                case DatabaseProvider.Sqlite:
                    var lite = new SqliteConnectionStringBuilder(settings.ConnectionString);
                    var file = lite.DataSource == ":memory:" || lite.Mode == SqliteOpenMode.Memory ? lite.DataSource : Path.GetFullPath(lite.DataSource);
                    return $"SQLite database {file}";
            }
        }
        catch (ArgumentException)
        {
            // Malformed connection string: the provider reports it when connecting.
        }

        return $"{settings.Provider} database";
    }
}

/// <summary>Runs <see cref="DataServiceCollectionExtensions.MigrateAsync"/> at startup.</summary>
file sealed class DatabaseInitializer(IDbContextFactory<YPoolDbContext> factory, DatabaseSettings settings,
    ILogger<DatabaseInitializer> log) : IHostedService
{
    private const string Fix = "Set Database:Provider and the provider's connection string, ConnectionStrings:<provider> or "
        + "ConnectionStrings:YPool (in appsettings.json, or environment variables such as Database__Provider and "
        + "ConnectionStrings__YPool).";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var target = DataServiceCollectionExtensions.Describe(settings);
        log.LogInformation("Preparing {Target}", target);

        try
        {
            await DataServiceCollectionExtensions.MigrateAsync(factory, cancellationToken);
        }
        catch (PostgresException postgresException) when (postgresException.SqlState == PostgresErrorCodes.InvalidPassword)
        {
            log.LogCritical("PostgreSQL rejected the user name or password. {Fix}", Fix);
            throw;
        }
        catch (SqlException sqlException) when (sqlException.Number == 18456)
        {
            log.LogCritical("SQL Server rejected the login. {Fix}", Fix);
            throw;
        }
        catch (DbException exception)
        {
            log.LogCritical(exception, "Could not reach or create the {Target}. Check that the server is running. {Fix}", target, Fix);
            throw;
        }

        log.LogInformation("Database ready");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
