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
using YPool.Common.Protocol.Messages;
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

        var reg = await PostAsync(http, "/applet/register", ("username", "webby"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"));
        Assert.Equal(("OK", "id=webby", "Account created"), (reg["status"], reg["cookie"], reg["message"]));
        Assert.Equal(32, reg["ycookie"].Length);

        var again = await PostAsync(http, "/applet/register", ("username", "webby"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"));
        Assert.Equal(("ERROR", "User name already taken"), (again["status"], again["message"]));

        // The old JSP paths are gone.
        using var oldPath = await http.PostAsync("/applet_login.jsp", new FormUrlEncodedContent([new("username", "webby"), new("password", "cue-tip-0")]));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, oldPath.StatusCode);
        var mismatch = await PostAsync(http, "/applet/register", ("username", "other"), ("password", "a"), ("confirm_password", "b"));
        Assert.Equal("Passwords do not match", mismatch["message"]);

        var bad = await PostAsync(http, "/applet/login", ("username", "webby"), ("password", "nope"));
        Assert.Equal(("ERROR", "Incorrect user name or password"), (bad["status"], bad["message"]));
        var unknown = await PostAsync(http, "/applet/login", ("username", "ghost"), ("password", "cue-tip-0"));
        Assert.Equal(bad["message"], unknown["message"]);

        var login = await PostAsync(http, "/applet/login", ("username", "webby"), ("password", "cue-tip-0"));
        Assert.Equal(("OK", "id=webby"), (login["status"], login["cookie"]));
        Assert.NotEqual(reg["ycookie"], login["ycookie"]);

        var change = await PostAsync(http, "/applet/change-password", ("username", "webby"), ("current_password", "cue-tip-0"),
            ("new_password", "cue-tip-2"), ("confirm_password", "cue-tip-2"));
        Assert.Equal(("OK", "Password changed"), (change["status"], change["message"]));
        var wrongCurrent = await PostAsync(http, "/applet/change-password", ("username", "webby"), ("current_password", "cue-tip-0"),
            ("new_password", "cue-tip-3"), ("confirm_password", "cue-tip-3"));
        Assert.Equal("Incorrect user name or password", wrongCurrent["message"]);
        Assert.Equal("OK", (await PostAsync(http, "/applet/login", ("username", "webby"), ("password", "cue-tip-2")))["status"]);
    }

    [SkippableFact]
    public async Task APasswordCantBeGuessedAtWithoutEnd()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();
        await PostAsync(http, "/applet/register", ("username", "target"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"));

        async Task<string> GuessAsync(string path, string field, string password)
        {
            var reply = await PostAsync(http, path, ("username", "target"), (field, password), ("new_password", "cue-tip-3"), ("confirm_password", "cue-tip-3"));

            return reply.GetValueOrDefault("message", "in");
        }

        // All at once, and by changing the password as well as by signing in.
        var guesses = await Task.WhenAll(Enumerable.Range(0, 30).Select(guess =>
            guess % 2 == 0 ? GuessAsync("/applet/login", "password", $"guess {guess}") : GuessAsync("/applet/change-password", "current_password", $"guess {guess}")));
        Assert.Equal(10, guesses.Count(message => message == "Incorrect user name or password"));
        Assert.Equal(20, guesses.Count(message => message.StartsWith("Too many wrong passwords. Wait ", StringComparison.Ordinal)));

        // Not even the right one is looked at now. Another account is as open as ever.
        Assert.StartsWith("Too many wrong passwords", await GuessAsync("/applet/login", "password", "cue-tip-0"));
        var other = await PostAsync(http, "/applet/register", ("username", "bystander"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"));
        Assert.Equal("OK", other["status"]);
        Assert.Equal("OK", (await PostAsync(http, "/applet/login", ("username", "bystander"), ("password", "cue-tip-0")))["status"]);
    }

    [SkippableFact]
    public async Task ARecoveryCodeResetsThePasswordAndCantBeGuessedEither()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();
        Assert.False((await PostAsync(http, "/applet/register", ("username", "older"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0")))
            .ContainsKey("recovery"));
        var register = await PostAsync(http, "/applet/register", ("username", "forgetful"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"),
            ("recovery", "1"));

        Task<Dictionary<string, string>> ResetAsync(string code) => PostAsync(http, "/applet/reset-password", ("username", "forgetful"),
            ("recovery_code", code), ("new_password", "cue-tip-1"), ("confirm_password", "cue-tip-1"), ("recovery", "1"));

        var reset = await ResetAsync(register["recovery"]);
        Assert.Equal(("OK", "id=forgetful"), (reset["status"], reset["cookie"]));
        Assert.NotEqual(register["recovery"], reset["recovery"]);
        Assert.Equal("OK", (await PostAsync(http, "/applet/login", ("username", "forgetful"), ("password", "cue-tip-1")))["status"]);

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal("Incorrect user name or recovery code", (await ResetAsync("AAAAA-AAAAA-AAAAA-AAAAA"))["message"]);
        }

        Assert.StartsWith("Too many wrong passwords", (await ResetAsync(reset["recovery"]))["message"]);
    }

    [SkippableFact]
    public async Task WhatANewPasswordHasToBeIsSaid()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();

        foreach (var (password, message) in new[]
        {
            ("short", "The password needs 8 characters or more"),
            ("password1", "That password is too easy to guess"),
            (new string('x', 200), "The password can have 128 characters at most"),
        })
        {
            var reply = await PostAsync(http, "/applet/register", ("username", "chooser"), ("password", password), ("confirm_password", password));
            Assert.Equal(("ERROR", message), (reply["status"], reply["message"]));
        }
    }

    /// <summary>Addresses are written into logs and histories, so a password in one isn't taken.</summary>
    [SkippableFact]
    public async Task APasswordOnlyCountsInTheBodyOfARequest()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();
        await PostAsync(http, "/applet/register", ("username", "bodily"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"));
        const string address = "/applet/login?username=bodily&password=cue-tip-0";

        using var get = await http.GetAsync(address);
        Assert.Equal(System.Net.HttpStatusCode.MethodNotAllowed, get.StatusCode);
        using var bare = await http.PostAsync(address, null);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, bare.StatusCode);
        Assert.Equal("ERROR", (await PostAsync(http, address, ("other", "field")))["status"]);

        using var huge = await http.PostAsync("/applet/login", new FormUrlEncodedContent([new("username", "bodily"), new("password", new string('x', 9000))]));
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, huge.StatusCode);
    }

    [SkippableFact]
    public async Task AnotherPasswordTakesOtherScreensOutOfTheRoom()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();
        var register = await PostAsync(http, "/applet/register", ("username", "mover"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"));

        await using var client = new ProtocolClient();
        await client.ConnectAsync(server.Services.GetRequiredService<GameServerService>().BoundPort);
        await client.OpenAsync("beginner_lounge");
        var port = (await client.NextAsync()).Control.Port;
        await client.NextAsync(); // banner
        await client.DataAsync(port, new ClientMessage.Login("id=mover", register["ycookie"], "agent", "us", 0, 0).ToArray());
        await client.NextAsync(frame => !frame.IsControl && TestClient.Is(frame.Payload, ServerMessageId.LoggedIn));

        var change = await PostAsync(http, "/applet/change-password", ("username", "mover"), ("current_password", "cue-tip-0"),
            ("new_password", "cue-tip-2"), ("confirm_password", "cue-tip-2"));
        Assert.Equal("OK", change["status"]);
        var shown = await client.NextAsync(frame => !frame.IsControl && TestClient.Is(frame.Payload, ServerMessageId.ShownOut));
        Assert.Equal((byte)RoomExit.SignInAgain, shown.Payload[1]);
    }

    [SkippableFact]
    public async Task OneServerSignsInOverHttpAndPlaysOverTcp()
    {
        Skip.IfNot(database.Available, database.SkipReason);
        await using var server = CreateServer();
        using var http = server.CreateClient();

        var reg = await PostAsync(http, "/applet/register", ("username", "tcpuser"), ("password", "cue-tip-0"), ("confirm_password", "cue-tip-0"));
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
            await client.DataAsync(open.Port, new ClientMessage.Login("id=tcpuser", token, "agent", "us", 0, 0).ToArray());
            var reply = await client.NextAsync();
            var welcomed = !reply.IsControl && TestClient.Is(reply.Payload, ServerMessageId.LoggedIn)
                && TestClient.Reader(reply.Payload).ReadString() == "tcpuser";
            Assert.Equal(accepted, welcomed);
        }
    }
}
