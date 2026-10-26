using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace YPool.Data.Tests;

/// <summary>
/// SQL Server: <c>YPOOL_TEST_SQLSERVER</c> (a connection string to the server, any database), or on Windows the
/// LocalDB instance that comes with Visual Studio (<c>(localdb)\MSSQLLocalDB</c>).
/// </summary>
public sealed class SqlServerFixture : DatabaseFixture
{
    public const string EnvironmentVariable = "YPOOL_TEST_SQLSERVER";

    public override DatabaseProvider Provider => DatabaseProvider.SqlServer;

    protected override async Task<(string?, string)> PrepareAsync()
    {
        var baseCs = Environment.GetEnvironmentVariable(EnvironmentVariable);

        if (baseCs is null && OperatingSystem.IsWindows())
        {
            baseCs = @"Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True";
        }

        if (baseCs is null)
        {
            return (null, $"No SQL Server configured; set {EnvironmentVariable} to run these tests.");
        }

        var probe = new SqlConnectionStringBuilder(baseCs) { InitialCatalog = "master", ConnectTimeout = 5, Pooling = false };

        try
        {
            await using var connection = new SqlConnection(probe.ConnectionString);
            await connection.OpenAsync();
        }
        catch (Exception exception) when (exception is SqlException or InvalidOperationException or TimeoutException)
        {
            return (null, $"SQL Server not reachable ({exception.Message}); set {EnvironmentVariable} to run these tests.");
        }

        return (new SqlConnectionStringBuilder(baseCs) { InitialCatalog = DatabaseName }.ConnectionString, "");
    }
}
