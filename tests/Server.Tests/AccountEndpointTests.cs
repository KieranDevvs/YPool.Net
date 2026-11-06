using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;
using YPool.Data.Tests;

namespace YPool.Server.Tests;

/// <summary>
/// The whole server (HTTP account endpoints and the TCP game server in one host) against a throw-away database of
/// each provider.
/// </summary>
public abstract class AccountEndpointTests<TFixture>(TFixture database) : IClassFixture<TFixture>
    where TFixture : DatabaseFixture
{
    private WebApplicationFactory<Program> CreateServer() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(hostBuilder =>
            hostBuilder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = database.Provider.ToString(),
                ["ConnectionStrings:YPool"] = database.ConnectionString,
                ["Server:Port"] = "0",
                ["Server:BindAddress"] = "127.0.0.1",
            })));

    private static async Task<Dictionary<string, string>> PostAsync(HttpClient http, string path, params (string, string)[] form)
    {
        var response = await http.PostAsync(path, new FormUrlEncodedContent(form.Select(field => KeyValuePair.Create(field.Item1, field.Item2))));
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.Headers.CacheControl is { NoStore: true, NoCache: true, MustRevalidate: true });
        var lines = body.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var result = new Dictionary<string, string> { ["status"] = lines[0] };

        foreach (var line in lines.Skip(1))
        {
            var equalsIndex = line.IndexOf('=');
            result[line[..equalsIndex]] = line[(equalsIndex + 1)..];
        }

        return result;
    }

    [SkippableFact]
    public async Task RegisterLoginAndChangePassword()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();

        var reg = await PostAsync(http, "/applet/register", ("username", "webby"), ("password", "pw"), ("confirm_password", "pw"));
        Assert.Equal(("OK", "id=webby", "Account created"), (reg["status"], reg["cookie"], reg["message"]));
        Assert.Equal(32, reg["ycookie"].Length);

        var again = await PostAsync(http, "/applet/register", ("username", "webby"), ("password", "pw"), ("confirm_password", "pw"));
        Assert.Equal(("ERROR", "User name already taken"), (again["status"], again["message"]));

        // The old JSP paths are gone.
        using var oldPath = await http.PostAsync("/applet_login.jsp", new FormUrlEncodedContent([new("username", "webby"), new("password", "pw")]));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, oldPath.StatusCode);
        var mismatch = await PostAsync(http, "/applet/register", ("username", "other"), ("password", "a"), ("confirm_password", "b"));
        Assert.Equal("Passwords do not match", mismatch["message"]);

        var bad = await PostAsync(http, "/applet/login", ("username", "webby"), ("password", "nope"));
        Assert.Equal(("ERROR", "Incorrect password"), (bad["status"], bad["message"]));
        var unknown = await PostAsync(http, "/applet/login", ("username", "ghost"), ("password", "pw"));
        Assert.Equal("User does not exist", unknown["message"]);

        var login = await PostAsync(http, "/applet/login", ("username", "webby"), ("password", "pw"));
        Assert.Equal(("OK", "id=webby"), (login["status"], login["cookie"]));
        Assert.NotEqual(reg["ycookie"], login["ycookie"]);

        var change = await PostAsync(http, "/applet/change-password", ("username", "webby"), ("current_password", "pw"),
            ("new_password", "pw2"), ("confirm_password", "pw2"));
        Assert.Equal(("OK", "Password changed"), (change["status"], change["message"]));
        var wrongCurrent = await PostAsync(http, "/applet/change-password", ("username", "webby"), ("current_password", "pw"),
            ("new_password", "x"), ("confirm_password", "x"));
        Assert.Equal("Current password is incorrect", wrongCurrent["message"]);
        Assert.Equal("OK", (await PostAsync(http, "/applet/login", ("username", "webby"), ("password", "pw2")))["status"]);
    }

    [SkippableFact]
    public async Task OneServerSignsInOverHttpAndPlaysOverTcp()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();

        var reg = await PostAsync(http, "/applet/register", ("username", "tcpuser"), ("password", "pw"), ("confirm_password", "pw"));
        Assert.Equal("OK", reg["status"]);
        var port = server.Services.GetRequiredService<GameServerService>().BoundPort;
        Assert.NotEqual(0, port);
        Assert.Contains($"TCP port {port}", await http.GetStringAsync("/"));

        // The token from the HTTP sign-in opens a game session on the same server's TCP port.
        foreach (var (token, accepted) in new[] { ("not-the-token", false), (reg["ycookie"], true) })
        {
            await using var client = new ProtocolClient();
            await client.ConnectAsync(port);
            await client.OpenAsync("beginner_lounge");
            var open = (await client.NextAsync()).Control;
            Assert.Equal((ControlMessageId.Opened, "beginner_lounge"), (open.Id, open.Text));
            await client.NextAsync(); // banner
            var login = new JavaDataWriter();
            login.WriteByte(0);
            login.WriteString("id=tcpuser");
            login.WriteString(token);
            login.WriteString("agent");
            login.WriteString("us");
            await client.DataAsync(open.Port, login.WrittenSpan);
            var reply = await client.NextAsync();
            var welcomed = !reply.IsControl && reply.Payload[0] == 0
                && new JavaDataReader(reply.Payload.AsMemory(1)).ReadString() == "tcpuser";
            Assert.Equal(accepted, welcomed);
        }
    }
}
