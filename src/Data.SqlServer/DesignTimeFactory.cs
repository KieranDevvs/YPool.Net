using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace YPool.Data.SqlServer;

/// <summary>Lets <c>dotnet ef</c> build the context for SQL Server at design time (no server is contacted).</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<YPoolDbContext>
{
    public YPoolDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<YPoolDbContext>();
        DataServiceCollectionExtensions.Configure(options,
            new DatabaseSettings(DatabaseProvider.SqlServer, DatabaseSettings.DefaultConnectionString(DatabaseProvider.SqlServer)));

        return new YPoolDbContext(options.Options);
    }
}
