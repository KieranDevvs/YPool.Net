using YPool.Data.Tests;

namespace YPool.Server.Tests;

public sealed class PostgreSqlAccountEndpointTests(PostgresFixture database) : AccountEndpointTests<PostgresFixture>(database);
