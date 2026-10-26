namespace YPool.Data.Tests;

public sealed class SqliteDatabaseTests(SqliteFixture database) : DatabaseTests<SqliteFixture>(database);
