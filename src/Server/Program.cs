using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using YPool.Server.Https;

namespace YPool.Server;

// The YPool server, in one process:
//   - the game server: the pool protocol on TCP (Server:Port, default 11998);
//   - HTTP (Urls, default http://0.0.0.0:5080): the account endpoints the client signs in with;
//   - the database (Database:Provider; ConnectionStrings:<provider> or ConnectionStrings:YPool), created and migrated
//     on startup if needed.

/// <summary>The entry point (also the marker for integration tests: <c>WebApplicationFactory&lt;Program&gt;</c>, which needs a non-static class).</summary>
public sealed class Program
{
    private Program()
    {
    }

    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            // Find appsettings.json next to the executable, whatever the working directory.
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.AddHttpsAddress();
        builder.Services.AddYPoolServer(builder.Configuration);

        var application = builder.Build();
        application.MapYPoolEndpoints();
        await application.RunAsync();
    }
}
