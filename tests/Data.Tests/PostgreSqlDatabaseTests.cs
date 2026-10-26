namespace YPool.Data.Tests;

public sealed class PostgreSqlDatabaseTests(PostgresFixture database) : DatabaseTests<PostgresFixture>(database);
