using System;
using Xunit;
using YPool.Client.Hosting;

namespace YPool.Client.Tests;

/// <summary>The browser client's parameters: defaults, then ypool.json, then the query string.</summary>
public sealed class WebClientParametersTests
{
    [Fact]
    public void ServedByTheGameServerItTalksToThatServer()
    {
        var parameters = WebClientParameters.Build(new Uri("http://games.example.com:5080/play/"), null);

        Assert.Equal("http://games.example.com:5080/", parameters["web_base"]);
        Assert.Equal("ws://games.example.com:5080/game", parameters[WebClientParameters.GameSocket]);
        Assert.Equal("beginner_lounge", parameters["room"]);
        Assert.Equal("us", parameters["intl_code"]);
    }

    [Fact]
    public void HttpsPagesUseASecureSocket()
    {
        var parameters = WebClientParameters.Build(new Uri("https://pool.example.com/"), null);

        Assert.Equal("wss://pool.example.com/game", parameters[WebClientParameters.GameSocket]);
    }

    [Fact]
    public void HostedElsewhereTheConfigurationNamesTheServer()
    {
        const string configuration = """
            {
              // comments are fine
              "server": "https://games.example.com/ypool",
              "parameters": { "room": "advanced_lounge", "label": "Advanced Lounge", "update": 2 },
            }
            """;

        var parameters = WebClientParameters.Build(new Uri("https://static.example.net/pool/index.html"), configuration);

        Assert.Equal("https://games.example.com/ypool/", parameters["web_base"]);
        Assert.Equal("wss://games.example.com/ypool/game", parameters[WebClientParameters.GameSocket]);
        Assert.Equal("advanced_lounge", parameters["room"]);
        Assert.Equal("Advanced Lounge", parameters["label"]);
        Assert.Equal("2", parameters["update"]);
    }

    [Fact]
    public void TheQueryStringOverridesEverything()
    {
        var parameters = WebClientParameters.Build(
            new Uri("https://static.example.net/?room=social_lounge&label=Social+Lounge&intl_code=de&server=http%3A%2F%2F10.0.0.5%3A5080"),
            """{ "server": "https://games.example.com/", "parameters": { "room": "advanced_lounge" } }""");

        Assert.Equal("social_lounge", parameters["room"]);
        Assert.Equal("Social Lounge", parameters["label"]);
        Assert.Equal("de", parameters["intl_code"]);
        Assert.Equal("http://10.0.0.5:5080/", parameters["web_base"]);
        Assert.Equal("ws://10.0.0.5:5080/game", parameters[WebClientParameters.GameSocket]);
    }

    [Fact]
    public void AnEmptyServerMeansThePagesOwnSite()
    {
        var parameters = WebClientParameters.Build(new Uri("http://localhost:5080/play/index.html"), """{ "server": "" }""");

        Assert.Equal("http://localhost:5080/", parameters["web_base"]);
    }
}
