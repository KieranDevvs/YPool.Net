namespace YPool.Data;

/// <summary>The database engines YPool can run on. Each has its own migrations assembly.</summary>
public enum DatabaseProvider
{
    PostgreSql,
    SqlServer,
    Sqlite,
}
