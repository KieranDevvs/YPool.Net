using YPool.Data.Tests;

namespace YPool.Server.Tests;

public sealed class SqliteAccountEndpointTests(SqliteFixture database) : AccountEndpointTests<SqliteFixture>(database);
