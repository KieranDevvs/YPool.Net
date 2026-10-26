using YPool.Data.Tests;

namespace YPool.Server.Tests;

public sealed class SqlServerAccountEndpointTests(SqlServerFixture database) : AccountEndpointTests<SqlServerFixture>(database);
