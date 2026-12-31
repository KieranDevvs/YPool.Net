using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Server.Http;
using YPool.Server.Rooms;
using YPool.Server.Upnp;

namespace YPool.Server.Tests;

/// <summary>How the server's settings (appsettings, environment, command line) reach its options.</summary>
public sealed class ServerOptionsBindingTests
{
    private static ServiceProvider Services(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection().AddLogging().AddYPoolServer(configuration).BuildServiceProvider();
    }

    private static T Options<T>(ServiceProvider services)
        where T : class => services.GetRequiredService<IOptions<T>>().Value;

    [Fact]
    public void WithoutSettingsTheDefaultsStand()
    {
        using var services = Services([]);
        var server = Options<ServerOptions>(services);
        var webClient = Options<WebClientOptions>(services);
        var upnp = Options<UpnpOptions>(services);

        Assert.Equal((11998, "0.0.0.0", "", "", "", ""), (server.Port, server.BindAddress, server.RequiredClientHash, server.CertificatePath, server.CertificateKeyPath, server.CertificatePassword));
        Assert.Equal((1000, 200), (server.MaxConnections, server.MaxConnectionsPerAddress));
        Assert.Equal((100, 30), (server.MaxWrongPasswordsPerAddress, server.MaxNewAccountsPerAddress));
        Assert.Equal((true, "/play", "webclient"), (webClient.Enabled, webClient.Path, webClient.Folder));
        Assert.Null(webClient.AllowedOrigins);
        Assert.Equal((false, true, 60, 3, "239.255.255.250:1900", "", "YPool"),
            (upnp.Enabled, upnp.ForwardWebPort, upnp.LeaseMinutes, upnp.DiscoverySeconds, upnp.SearchAddress, upnp.DescriptionAddress, upnp.Description));
    }

    [Fact]
    public void EverySettingIsBound()
    {
        using var services = Services(new()
        {
            ["Server:Port"] = "12000",
            ["Server:BindAddress"] = "127.0.0.1",
            ["Server:RequiredClientHash"] = "abc",
            ["Server:MaxConnections"] = "50",
            ["Server:MaxConnectionsPerAddress"] = "0",
            ["Server:MaxWrongPasswordsPerAddress"] = "7",
            ["Server:MaxNewAccountsPerAddress"] = "8",
            ["Server:CertificatePath"] = "game.pem",
            ["Server:CertificateKeyPath"] = "game.key",
            ["Server:CertificatePassword"] = "secret",
            ["WebClient:Enabled"] = "false",
            ["WebClient:Path"] = "/",
            ["WebClient:Folder"] = "site",
            ["WebClient:AllowedOrigins:0"] = "https://a.example",
            ["WebClient:AllowedOrigins:1"] = "https://b.example",
            ["Upnp:Enabled"] = "true",
            ["Upnp:ForwardWebPort"] = "false",
            ["Upnp:LeaseMinutes"] = "5",
            ["Upnp:DiscoverySeconds"] = "1",
            ["Upnp:SearchAddress"] = "10.0.0.1:1900",
            ["Upnp:DescriptionAddress"] = "http://10.0.0.1/desc.xml",
            ["Upnp:Description"] = "Pool",
        });
        var server = Options<ServerOptions>(services);
        var webClient = Options<WebClientOptions>(services);
        var upnp = Options<UpnpOptions>(services);

        // Relative certificate paths come out resolved (from the content root, here the working directory).
        Assert.Equal((12000, "127.0.0.1", "abc", System.IO.Path.GetFullPath("game.pem"), System.IO.Path.GetFullPath("game.key"), "secret"),
            (server.Port, server.BindAddress, server.RequiredClientHash, server.CertificatePath, server.CertificateKeyPath, server.CertificatePassword));
        Assert.Equal((50, 0), (server.MaxConnections, server.MaxConnectionsPerAddress));
        Assert.Equal((7, 8), (server.MaxWrongPasswordsPerAddress, server.MaxNewAccountsPerAddress));
        Assert.Equal((false, "/", "site"), (webClient.Enabled, webClient.Path, webClient.Folder));
        Assert.Equal(["https://a.example", "https://b.example"], webClient.AllowedOrigins!);
        Assert.Equal((true, false, 5, 1, "10.0.0.1:1900", "http://10.0.0.1/desc.xml", "Pool"),
            (upnp.Enabled, upnp.ForwardWebPort, upnp.LeaseMinutes, upnp.DiscoverySeconds, upnp.SearchAddress, upnp.DescriptionAddress, upnp.Description));
    }

    [Fact]
    public void KeysIgnoreCaseAndUnknownKeysAreIgnored()
    {
        using var services = Services(new() { ["server:port"] = "1234", ["SERVER:CERTIFICATEPATH"] = "q.pfx", ["Server:NoSuchSetting"] = "1" });
        var server = Options<ServerOptions>(services);

        Assert.Equal((1234, System.IO.Path.GetFullPath("q.pfx")), (server.Port, server.CertificatePath));
    }

    [Fact]
    public void AnEmptyTextValueIsEmptyText()
    {
        using var services = Services(new() { ["Server:BindAddress"] = "", ["Upnp:Description"] = "" });

        Assert.Equal("", Options<ServerOptions>(services).BindAddress);
        Assert.Equal("", Options<UpnpOptions>(services).Description);
    }

    [Theory]
    [InlineData("Server:Port")]
    [InlineData("Upnp:Enabled")]
    public void AnEmptyNumberOrSwitchIsAnError(string key)
    {
        using var services = Services(new() { [key] = "" });

        Assert.Throws<InvalidOperationException>(() => (Options<ServerOptions>(services), Options<UpnpOptions>(services)));
    }

    [Fact]
    public void AValueOfTheWrongTypeIsAnError()
    {
        using var services = Services(new() { ["Server:Port"] = "lots" });

        Assert.Throws<InvalidOperationException>(() => Options<ServerOptions>(services));
    }

    [Theory]
    [InlineData("12000", 12000)]
    [InlineData(" 12000 ", 12000)]
    [InlineData("+7", 7)]
    [InlineData("-1", -1)]
    [InlineData("0x10", 16)]
    [InlineData("#10", 16)]
    public void NumbersAreReadAsTheFrameworkReadsThem(string value, int expected)
    {
        using var services = Services(new() { ["Server:Port"] = value });

        Assert.Equal(expected, Options<ServerOptions>(services).Port);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("99999999999")]
    [InlineData("1,000")]
    public void NumbersThatArentIntegersAreErrors(string value)
    {
        using var services = Services(new() { ["Server:Port"] = value });

        Assert.Throws<InvalidOperationException>(() => Options<ServerOptions>(services));
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData(" True ", true)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    public void SwitchesAreTrueOrFalse(string value, bool expected)
    {
        using var services = Services(new() { ["Upnp:Enabled"] = value });

        Assert.Equal(expected, Options<UpnpOptions>(services).Enabled);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("on")]
    public void SwitchesAreNotNumbersOrWords(string value)
    {
        using var services = Services(new() { ["Upnp:Enabled"] = value });

        Assert.Throws<InvalidOperationException>(() => Options<UpnpOptions>(services));
    }

    [Fact]
    public void ListsAreInNumberOrderWithGapsClosed()
    {
        using var services = Services(new()
        {
            ["WebClient:AllowedOrigins:10"] = "ten",
            ["WebClient:AllowedOrigins:2"] = "two",
            ["WebClient:AllowedOrigins:0"] = "zero",
            ["WebClient:AllowedOrigins:x"] = "x",
        });

        Assert.Equal(["zero", "two", "ten", "x"], Options<WebClientOptions>(services).AllowedOrigins!);
    }

    [Fact]
    public void ListItemsMayBeEmptyButNotMissing()
    {
        using var services = Services(new()
        {
            ["WebClient:AllowedOrigins:0"] = "",
            ["WebClient:AllowedOrigins:1:Nested"] = "n",
            ["WebClient:AllowedOrigins:2"] = "b",
        });

        Assert.Equal(["", "b"], Options<WebClientOptions>(services).AllowedOrigins!);
    }

    [Fact]
    public void AListGivenAsOneValueIsNotAList()
    {
        using var services = Services(new() { ["WebClient:AllowedOrigins"] = "https://a.example" });

        Assert.Null(Options<WebClientOptions>(services).AllowedOrigins);
    }

    [Fact]
    public void ASettingGivenAsASectionIsIgnored()
    {
        using var services = Services(new() { ["Server:Port:Value"] = "5", ["Server:BindAddress:Inner"] = "x" });

        Assert.Equal((11998, "0.0.0.0"), (Options<ServerOptions>(services).Port, Options<ServerOptions>(services).BindAddress));
    }

    [Fact]
    public void AListWhoseItemsAreAllSectionsIsEmpty()
    {
        using var services = Services(new() { ["WebClient:AllowedOrigins:0:Nested"] = "n" });

        Assert.Empty(Options<WebClientOptions>(services).AllowedOrigins!);
    }
}
