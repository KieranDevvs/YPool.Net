using System;
using System.Threading.Tasks;
using Npgsql;

namespace YPool.Data.Tests;

/// <summary>
/// PostgreSQL: <c>YPOOL_TEST_POSTGRES</c> (a connection string to any database on the server, typically
/// <c>postgres</c>), or a local server with user/password postgres.
/// </summary>
public sealed class PostgresFixture : DatabaseFixture
{
    public const string EnvironmentVariable = "YPOOL_TEST_POSTGRES";

    private string _admin = "";

    public override DatabaseProvider Provider => DatabaseProvider.PostgreSql;

    protected override async Task<(string?, string)> PrepareAsync()
    {
        var baseCs = Environment.GetEnvironmentVariable(EnvironmentVariable)
            ?? "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=postgres";
        _admin = new NpgsqlConnectionStringBuilder(baseCs) { Timeout = 3, Pooling = false }.ConnectionString;

        try
        {
            await using var connection = new NpgsqlConnection(_admin);
            await connection.OpenAsync();
        }
        catch (Exception exception) when (exception is NpgsqlException or System.Net.Sockets.SocketException or TimeoutException)
        {
            return (null, $"PostgreSQL not reachable ({exception.Message}); set {EnvironmentVariable} to run these tests.");
        }

        return (new NpgsqlConnectionStringBuilder(baseCs) { Database = DatabaseName }.ConnectionString, "");
    }

    protected override async Task DropAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(_admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{DatabaseName}\" WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }
}
