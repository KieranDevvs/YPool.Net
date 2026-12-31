using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Common.Protocol;
using YPool.Data;
using YPool.Server.Http;
using YPool.Server.Https;
using YPool.Server.Net;
using YPool.Server.Persistence;
using YPool.Server.Rooms;
using YPool.Server.Upnp;

namespace YPool.Server;

/// <summary>Wires up the YPool server: the database, the game server (TCP) and the HTTP endpoints.</summary>
public static class ServerHosting
{
    /// <summary>
    /// Registers everything the server runs. The hosted services start in this order: the database is created or
    /// migrated, the persistence worker starts, then the game server loads the rooms and starts listening. The
    /// HTTP endpoints start after them, so nothing is served before the database is ready.
    /// </summary>
    public static IServiceCollection AddYPoolServer(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureFrom<ServerOptions>(configuration.GetSection(ServerOptions.Section), ServerOptions.Bind);
        services.AddOptions<ServerOptions>().PostConfigure<IServiceProvider>((options, provider) =>
        {
            ServerOptions.UseWebCertificate(options, configuration);
            // Relative to the content root, as Kestrel resolves its own certificate paths.
            var root = provider.GetService<IHostEnvironment>()?.ContentRootPath ?? System.IO.Directory.GetCurrentDirectory();
            options.CertificatePath = ServerOptions.Resolve(options.CertificatePath, root);
            options.CertificateKeyPath = ServerOptions.Resolve(options.CertificateKeyPath, root);
        });
        services.ConfigureFrom<WebClientOptions>(configuration.GetSection(WebClientOptions.Section), WebClientOptions.Bind);

        // Browser pages on other sites (a separately hosted web client) may call the account endpoints.
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<WebClientOptions>>((cors, webClient) =>
            cors.AddPolicy(CorsPolicy, policy => policy.SetIsOriginAllowed(webClient.Value.AllowsOrigin).AllowAnyHeader().WithMethods("GET", "POST")));
        services.AddYPoolData();
        services.AddSingleton<StorePersistence>();
        services.AddSingleton<IPoolPersistence>(serviceProvider => serviceProvider.GetRequiredService<StorePersistence>());
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<StorePersistence>());
        services.AddSingleton<GameServerService>();
        services.AddSingleton<AccountGuard>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<GameServerService>());

        // The web side's connections have a limit too. (The game port has a Kestrel of its own.)
        services.AddOptions<KestrelServerOptions>().Configure<IOptions<ServerOptions>, TimeProvider, ILoggerFactory>((kestrel, server, clock, loggers) =>
        {
            var gate = new ConnectionGate("web", server.Value.MaxConnections * ServerOptions.WebConnections,
                server.Value.MaxConnectionsPerAddress * ServerOptions.WebConnections, clock, loggers.CreateLogger<ConnectionGate>());
            kestrel.ConfigureEndpointDefaults(listen => listen.Use(gate.Guard));
        });

        // Port forwarding on the router (off unless Upnp:Enabled): once everything is listening.
        services.ConfigureFrom<UpnpOptions>(configuration.GetSection(UpnpOptions.Section), UpnpOptions.Bind);
        services.AddSingleton<UpnpPortForwarding>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<UpnpPortForwarding>());

        services.AddYPoolHttps(configuration);

        return services;
    }

    /// <summary>The CORS policy of the endpoints a browser client calls (<see cref="WebClientOptions.AllowedOrigins"/>).</summary>
    public const string CorsPolicy = "ypool-web-client";

    /// <summary>
    /// Maps the HTTP side: a status page, the account endpoints, the game socket (<c>/game</c>) and the browser
    /// client's files (<c>/play/</c>). The status page moves to <c>/status</c> when the client is served at the root.
    /// </summary>
    public static WebApplication MapYPoolEndpoints(this WebApplication application)
    {
        application.UseYPoolHttps();
        application.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
        application.UseCors();
        var webClient = application.UseWebClient();
        var webClientStatus = webClient is null ? "not installed" : $"{webClient}/";

        application.MapGet(webClient == "" ? "/status" : "/", (GameServerService game, IOptions<ServerOptions> options, UpnpPortForwarding forwarding,
            ServerCertificates certificates) => Results.Text(
            $"YPool server is running.\n"
            + $"Game protocol: TCP port {(game.BoundPort != 0 ? game.BoundPort : options.Value.Port)}{(game.UsesTls ? " (TLS)" : "")}, and WebSocket /{GameRoutes.Socket}.\n"
            + $"Account endpoints: /{AccountRoutes.Login}, /{AccountRoutes.Register}, /{AccountRoutes.ChangePassword}, /{AccountRoutes.ResetPassword}\n"
            + $"Web client: {webClientStatus}\n"
            + $"HTTPS: {certificates.Status}\n"
            + $"Port forwarding (UPnP): {forwarding.Status ?? "off"}\n"));
        application.MapAccountEndpoints();
        application.MapGameSocket();

        return application;
    }
}
