using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using YPool.Data.Tests;

namespace YPool.Server.Tests;

/// <summary>The server hosting the browser client's files, and the browser rules (CORS, origins) of its endpoints.</summary>
public sealed class WebClientHostingTests(SqliteFixture database) : IClassFixture<SqliteFixture>, IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ypool-webclient-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private WebApplicationFactory<Program> CreateServer(params (string Key, string Value)[] settings)
    {
        var configuration = new Dictionary<string, string?>
        {
            ["Database:Provider"] = database.Provider.ToString(),
            ["ConnectionStrings:YPool"] = database.ConnectionString,
            ["Server:Port"] = "0",
            ["Server:BindAddress"] = "127.0.0.1",
            ["WebClient:Folder"] = _folder,
        };

        foreach (var (key, value) in settings)
        {
            configuration[key] = value;
        }

        return new WebApplicationFactory<Program>().WithWebHostBuilder(hostBuilder =>
            hostBuilder.ConfigureAppConfiguration((_, builder) => builder.AddInMemoryCollection(configuration)));
    }

    private void Publish()
    {
        File.WriteAllText(Path.Combine(_folder, "index.html"), "<html>ypool</html>");
        Directory.CreateDirectory(Path.Combine(_folder, "_framework"));
        File.WriteAllBytes(Path.Combine(_folder, "_framework", "dotnet.native.wasm"), [0, 0x61, 0x73, 0x6d]);
        File.WriteAllText(Path.Combine(_folder, "main.js"), "// plain");
        File.WriteAllText(Path.Combine(_folder, "main.js.br"), "// brotli");
    }

    [SkippableFact]
    public async Task TheClientIsServedAtPlay()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        Publish();
        await using var server = CreateServer();
        using var http = server.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // /play → /play/, so the page's relative addresses work.
        using var redirect = await http.GetAsync("/play?room=advanced_lounge");

        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal("/play/?room=advanced_lounge", redirect.Headers.Location!.OriginalString);

        using var page = await http.GetAsync("/play/");

        Assert.Equal("<html>ypool</html>", await page.Content.ReadAsStringAsync());
        Assert.Equal("text/html", page.Content.Headers.ContentType!.MediaType);

        using var wasm = await http.GetAsync("/play/_framework/dotnet.native.wasm");

        Assert.Equal("application/wasm", wasm.Content.Headers.ContentType!.MediaType);
        Assert.Contains("Web client: /play/", await http.GetStringAsync("/"));
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/play/missing.js")).StatusCode);
    }

    [SkippableFact]
    public async Task CompressedCopiesAreSentWhenAccepted()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        Publish();
        await using var server = CreateServer();
        using var http = server.CreateClient();

        using var plainRequest = new HttpRequestMessage(HttpMethod.Get, "/play/main.js");
        using var plain = await http.SendAsync(plainRequest);

        Assert.Equal("// plain", await plain.Content.ReadAsStringAsync());

        using var brotliRequest = new HttpRequestMessage(HttpMethod.Get, "/play/main.js");
        brotliRequest.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        using var brotli = await http.SendAsync(brotliRequest);

        Assert.Equal(["br"], brotli.Content.Headers.ContentEncoding);
        Assert.Equal("text/javascript", brotli.Content.Headers.ContentType!.MediaType);
        Assert.Equal("// brotli", await brotli.Content.ReadAsStringAsync());

        // The browser keeps a copy and checks it hasn't changed.
        using var again = new HttpRequestMessage(HttpMethod.Get, "/play/main.js");
        again.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        again.Headers.IfNoneMatch.Add(brotli.Headers.ETag!);
        using var notModified = await http.SendAsync(again);

        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
    }

    [SkippableFact]
    public async Task AtTheRootTheStatusPageMoves()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        Publish();
        await using var server = CreateServer(("WebClient:Path", "/"));
        using var http = server.CreateClient();

        Assert.Equal("<html>ypool</html>", await http.GetStringAsync("/"));
        Assert.Contains("Web client: /", await http.GetStringAsync("/status"));
    }

    [SkippableFact]
    public async Task WithoutTheFilesNothingIsServed()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/play/")).StatusCode);
        Assert.Contains("Web client: not installed", await http.GetStringAsync("/"));
    }

    [SkippableTheory]
    [InlineData(null, "https://anywhere.example.com", true)]
    [InlineData("https://pool.example.com", "https://pool.example.com", true)]
    [InlineData("https://pool.example.com", "https://elsewhere.example.com", false)]
    public async Task PagesElsewhereMayUseTheAccountEndpoints(string? allowed, string origin, bool expected)
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = allowed is null ? CreateServer() : CreateServer(("WebClient:AllowedOrigins:0", allowed));
        using var http = server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/applet/login")
        {
            Content = new FormUrlEncodedContent([new("username", "nobody"), new("password", "pw")]),
        };
        request.Headers.Add("Origin", origin);

        using var response = await http.SendAsync(request);
        var allowedOrigin = response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;

        Assert.Equal(expected ? origin : null, allowedOrigin);
    }

    [SkippableFact]
    public async Task TheStatusPageReportsPortForwarding()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var router = new FakeRouter();
        await router.StartAsync();
        await using var server = CreateServer(("Upnp:Enabled", "true"), ("Upnp:SearchAddress", router.SearchAddress.ToString()));
        using var http = server.CreateClient();

        var port = server.Services.GetRequiredService<GameServerService>().BoundPort;
        // The web port is the configured one (Urls: 5080): the test server doesn't listen on it, Kestrel would.
        var expected = $"Port forwarding (UPnP): TCP {port} (game), 5080 (web) forwarded to 127.0.0.1 on 203.0.113.7";
        var status = await http.GetStringAsync("/");

        for (var waited = 0; !status.Contains(expected, StringComparison.Ordinal) && waited < 10_000; waited += 50)
        {
            await Task.Delay(50);
            status = await http.GetStringAsync("/");
        }

        Assert.Contains(expected, status);

        // Stopping the server removes it.
        await server.DisposeAsync();

        Assert.Empty(router.Mappings);
    }

    [SkippableFact]
    public async Task WithoutUpnpTheStatusPageSaysSo()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();

        Assert.Contains("Port forwarding (UPnP): off", await http.GetStringAsync("/"));
    }

    [SkippableFact]
    public async Task TheGameSocketIsOnlyForWebSockets()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();

        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/game")).StatusCode);
    }
}
