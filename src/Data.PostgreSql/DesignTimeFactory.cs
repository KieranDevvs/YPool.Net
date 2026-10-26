using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace YPool.Data.PostgreSql;

/// <summary>Lets <c>dotnet ef</c> build the context for PostgreSQL at design time (no server is contacted).</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<YPoolDbContext>
{
    public YPoolDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<YPoolDbContext>();
        DataServiceCollectionExtensions.Configure(options,
            new DatabaseSettings(DatabaseProvider.PostgreSql, DatabaseSettings.DefaultConnectionString(DatabaseProvider.PostgreSql)));

        return new YPoolDbContext(options.Options);
    }
}
