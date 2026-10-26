namespace YPool.Data.Tests;

public sealed class SqlServerDatabaseTests(SqlServerFixture database) : DatabaseTests<SqlServerFixture>(database);
