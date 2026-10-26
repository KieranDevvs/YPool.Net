using System;
using System.IO;
using Microsoft.Extensions.Configuration;

namespace YPool.Data;

/// <summary>Which database to use and how to reach it.</summary>
/// <param name="Provider">The engine.</param>
/// <param name="ConnectionString">An ADO.NET connection string for that engine.</param>
public sealed record DatabaseSettings(DatabaseProvider Provider, string ConnectionString)
{
    /// <summary>Configuration key of the provider (<c>Database:Provider</c>; env <c>Database__Provider</c>).</summary>
    public const string ProviderKey = "Database:Provider";

    /// <summary>
    /// Name of the connection string that applies whatever the provider (<c>ConnectionStrings:YPool</c>). When it is
    /// not set, the provider's own entry is used (<c>ConnectionStrings:PostgreSql</c>, <c>:SqlServer</c> or
    /// <c>:Sqlite</c>), so a configuration can hold one per provider and switch with <see cref="ProviderKey"/> alone.
    /// </summary>
    public const string ConnectionStringName = "YPool";

    /// <summary>The provider used when none is configured.</summary>
    public const DatabaseProvider DefaultProvider = DatabaseProvider.PostgreSql;

    /// <summary>Name of the assembly holding the provider's migrations.</summary>
    public static string MigrationsAssembly(DatabaseProvider provider) => provider switch
    {
        DatabaseProvider.PostgreSql => "YPool.Data.PostgreSql",
        DatabaseProvider.SqlServer => "YPool.Data.SqlServer",
        DatabaseProvider.Sqlite => "YPool.Data.Sqlite",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>
    /// The connection string used when none is configured: a local PostgreSQL (user and password
    /// <c>postgres</c>), the local SQL Server with Windows authentication, or a SQLite file in the user's
    /// local application-data folder.
    /// </summary>
    public static string DefaultConnectionString(DatabaseProvider provider) => provider switch
    {
        DatabaseProvider.PostgreSql => "Host=localhost;Port=5432;Database=ypool;Username=postgres;Password=postgres",
        DatabaseProvider.SqlServer => "Server=localhost;Database=ypool;Integrated Security=True;TrustServerCertificate=True",
        DatabaseProvider.Sqlite => $"Data Source={Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "YPool", "ypool.db")}",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>
    /// Parses a provider name, case-insensitively: <c>PostgreSql</c> (also <c>postgres</c>, <c>pg</c>,
    /// <c>npgsql</c>), <c>SqlServer</c> (also <c>mssql</c>, <c>sql-server</c>), <c>Sqlite</c> (also <c>sqlite3</c>).
    /// </summary>
    public static bool TryParseProvider(string? value, out DatabaseProvider provider)
    {
        var key = (value ?? "").Trim().Replace("-", "").Replace("_", "").Replace(" ", "").ToLowerInvariant();

        switch (key)
        {
            case "postgresql" or "postgres" or "pg" or "pgsql" or "npgsql":
                provider = DatabaseProvider.PostgreSql;
                return true;
            case "sqlserver" or "mssql" or "mssqlserver" or "microsoftsqlserver":
                provider = DatabaseProvider.SqlServer;
                return true;
            case "sqlite" or "sqlite3":
                provider = DatabaseProvider.Sqlite;
                return true;
            default:
                provider = default;
                return false;
        }
    }

    /// <summary>
    /// Resolves the settings: explicit values win, then configuration (<see cref="ProviderKey"/>;
    /// <c>ConnectionStrings:YPool</c>, else <c>ConnectionStrings:&lt;provider&gt;</c>), then the defaults.
    /// </summary>
    /// <exception cref="InvalidOperationException">The configured provider name is not recognised.</exception>
    public static DatabaseSettings Resolve(IConfiguration? configuration, DatabaseProvider? provider = null, string? connectionString = null)
    {
        DatabaseProvider resolvedProvider;

        if (provider is { } explicitProvider)
        {
            resolvedProvider = explicitProvider;
        }
        else
        {
            var configured = configuration?[ProviderKey];

            if (string.IsNullOrWhiteSpace(configured))
            {
                resolvedProvider = DefaultProvider;
            }
            else if (!TryParseProvider(configured, out resolvedProvider))
            {
                throw new InvalidOperationException(
                    $"Unknown database provider '{configured}' in {ProviderKey}. Use PostgreSql, SqlServer or Sqlite.");
            }
        }

        var resolvedConnectionString = connectionString;

        if (string.IsNullOrWhiteSpace(resolvedConnectionString))
        {
            resolvedConnectionString = configuration?.GetConnectionString(ConnectionStringName);
        }

        if (string.IsNullOrWhiteSpace(resolvedConnectionString))
        {
            resolvedConnectionString = configuration?.GetConnectionString(resolvedProvider.ToString());
        }

        if (string.IsNullOrWhiteSpace(resolvedConnectionString))
        {
            resolvedConnectionString = DefaultConnectionString(resolvedProvider);
        }

        return new DatabaseSettings(resolvedProvider, resolvedConnectionString);
    }
}
