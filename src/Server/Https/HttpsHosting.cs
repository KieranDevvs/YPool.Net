using System;
using System.Linq;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using YPool.Server.Net;

namespace YPool.Server.Https;

/// <summary>Wires up encryption (<see cref="HttpsOptions"/>).</summary>
internal static class HttpsHosting
{
    public static IServiceCollection AddYPoolHttps(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureFrom<HttpsOptions>(configuration.GetSection(HttpsOptions.Section), HttpsOptions.Bind);
        services.AddSingleton<ServerCertificates>();
        services.AddSingleton<AcmeChallenges>();
        services.AddSingleton<CertificateRenewal>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<CertificateRenewal>());
        services.AddOptions<KestrelServerOptions>().Configure<ServerCertificates>((kestrel, certificates) =>
        {
            if (!certificates.IsOn)
            {
                return;
            }

            // Asked at every connection, so that a new certificate needs no new start, with those that vouch for it, which some clients can't do without.
            kestrel.ConfigureHttpsDefaults(https =>
            {
                https.ServerCertificateSelector = (_, _) => certificates.Current.TargetCertificate;
                https.OnAuthenticate = (_, tls) =>
                {
                    tls.ServerCertificateSelectionCallback = null;
                    tls.ServerCertificateContext = certificates.Current;
                };
            });
        });

        return services;
    }

    /// <summary>Adds the HTTPS port to the addresses that the web side listens on.</summary>
    public static void AddHttpsAddress(this WebApplicationBuilder builder)
    {
        var options = new HttpsOptions();
        HttpsOptions.Bind(options, builder.Configuration.GetSection(HttpsOptions.Section));

        if (!options.Enabled)
        {
            return;
        }

        var addresses = (builder.Configuration[WebHostDefaults.ServerUrlsKey] ?? "http://0.0.0.0:5080")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (!addresses.Any(address => address.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && address.EndsWith($":{options.Port}", StringComparison.Ordinal)))
        {
            builder.WebHost.UseUrls([.. addresses, $"https://0.0.0.0:{options.Port}"]);
        }
    }

    /// <summary>
    /// Answers Let's Encrypt, and sends whoever comes over the internet without encryption to where there is some. On this computer and on the same
    /// network they may go on without: no certificate is made out to those addresses.
    /// </summary>
    public static void UseYPoolHttps(this WebApplication application)
    {
        var certificates = application.Services.GetRequiredService<ServerCertificates>();

        if (!certificates.IsOn)
        {
            return;
        }

        var challenges = application.Services.GetRequiredService<AcmeChallenges>();
        var port = application.Services.GetRequiredService<IOptions<HttpsOptions>>().Value.Port;

        application.Use(async (http, next) =>
        {
            var request = http.Request;

            if (request.Path.StartsWithSegments(AcmeChallenges.Path, out var token))
            {
                await (challenges.Answer(token.Value?.TrimStart('/') ?? "") is { } answer ? Results.Text(answer) : Results.NotFound()).ExecuteAsync(http);
            }
            else if (request.IsHttps || !IsFromOutside(http, certificates.Name))
            {
                await next();
            }
            else if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            {
                var host = port == 443 ? new HostString(request.Host.Host) : new HostString(request.Host.Host, port);
                http.Response.Redirect($"https://{host}{request.PathBase}{request.Path}{request.QueryString}");
            }
            else
            {
                // Too late for what has been sent, but nobody goes on like that without noticing.
                http.Response.StatusCode = StatusCodes.Status403Forbidden;
                await http.Response.WriteAsync("ERROR\r\nmessage=Use the server's https address\r\n");
            }
        });
    }

    private static bool IsFromOutside(HttpContext http, string name)
    {
        var address = http.Connection.RemoteIpAddress;

        if (address is not null && NetworkAddress.KeyOf(address) is null)
        {
            return false;
        }

        // Some routers pass everybody on as if they were on this network; but they still ask for the server by its address outside.
        var host = http.Request.Host.Host.Trim('[', ']');

        return (address is not null && NetworkAddress.IsPublic(address))
            || (host.Length > 0 && string.Equals(host, name, StringComparison.OrdinalIgnoreCase))
            || (IPAddress.TryParse(host, out var asked) && NetworkAddress.IsPublic(asked));
    }
}
