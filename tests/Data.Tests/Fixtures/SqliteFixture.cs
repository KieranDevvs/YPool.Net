using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace YPool.Data.Tests;

/// <summary>SQLite: a file in a new temporary folder (always available).</summary>
public sealed class SqliteFixture : DatabaseFixture
{
    public override DatabaseProvider Provider => DatabaseProvider.Sqlite;

    /// <summary>The folder holding the database; it doesn't exist until the database is created.</summary>
    public string Folder { get; } = Path.Combine(Path.GetTempPath(), "ypool-tests", Guid.NewGuid().ToString("N")[..12]);

    protected override Task<(string?, string)> PrepareAsync() =>
        Task.FromResult<(string?, string)>(
            (new SqliteConnectionStringBuilder { DataSource = Path.Combine(Folder, $"{DatabaseName}.db") }.ConnectionString, ""));

    protected override async Task DropAsync()
    {
        await base.DropAsync();
        SqliteConnection.ClearAllPools();

        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: a temp folder.
        }
    }
}
