using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Server.Net;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>How many connections the server takes, from one address and in all.</summary>
public sealed class ConnectionGateTests
{
    private readonly SettableClock _clock = new();
    private readonly WrittenLog _log = new();

    private ConnectionGate Gate(int most = 1000, int perAddress = 200) => new("game", most, perAddress, _clock, _log);

    private static List<IDisposable?> Enter(ConnectionGate gate, string address, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => gate.Enter(IPAddress.Parse(address)))];

    private static int Admitted(IEnumerable<IDisposable?> places) => places.Count(place => place is not null);

    [Fact]
    public void OneAddressHasSoManyAtOnceAndOthersStillComeIn()
    {
        var gate = Gate();
        var places = Enter(gate, "203.0.113.5", 250);
        Assert.Equal(200, Admitted(places));
        Assert.Equal(1, Admitted(Enter(gate, "203.0.113.6", 1)));

        // Time alone frees none of them. One that ends does, once, however often it is said.
        _clock.Pass(TimeSpan.FromMinutes(5));
        Assert.Equal(0, Admitted(Enter(gate, "203.0.113.5", 1)));
        places[0]!.Dispose();
        places[0]!.Dispose();
        Assert.Equal(1, Admitted(Enter(gate, "203.0.113.5", 2)));
    }

    [Fact]
    public void OneAddressOpensSoManyAMinute()
    {
        var gate = Gate();

        int ComeAndGo(int count) => Enumerable.Range(0, count).Count(_ =>
        {
            using var place = gate.Enter(IPAddress.Parse("203.0.113.5"));

            return place is not null;
        });

        Assert.Equal(200, ComeAndGo(1000));
        _clock.Pass(TimeSpan.FromSeconds(30));
        Assert.Equal(100, ComeAndGo(1000));
        _clock.Pass(TimeSpan.FromMinutes(1));
        Assert.Equal(200, ComeAndGo(1000));
    }

    [Fact]
    public void AllAddressesTogetherHaveSoMany()
    {
        var gate = Gate(most: 1000);
        var places = Enumerable.Range(0, 1200).Select(index => gate.Enter(new IPAddress([198, 51, (byte)(index / 250), (byte)(index % 250)]))).ToList();
        Assert.Equal(1000, Admitted(places));
        places[7]!.Dispose();
        Assert.NotNull(gate.Enter(IPAddress.Parse("203.0.113.5")));
        Assert.Null(gate.Enter(IPAddress.Parse("203.0.113.5")));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    public void ThisComputerOnlyCountsInAll(string address) => Assert.Equal(1000, Admitted(Enter(Gate(), address, 1200)));

    [Theory]
    [InlineData("203.0.113.5", "::ffff:203.0.113.5", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    public void WhatCountsAsOneAddress(string one, string other, bool isSame)
    {
        var gate = Gate(perAddress: 1);
        Assert.NotNull(gate.Enter(IPAddress.Parse(one)));
        Assert.Equal(isSame, gate.Enter(IPAddress.Parse(other)) is null);
    }

    [Fact]
    public void ZeroIsNoLimit() => Assert.Equal(5000, Admitted(Enter(Gate(most: 0, perAddress: 0), "203.0.113.5", 5000)));

    [Fact]
    public void TheLogHasOneLineAMinute()
    {
        var gate = Gate(perAddress: 1);
        Enter(gate, "203.0.113.5", 100);
        var line = Assert.Single(_log.Entries);
        Assert.Contains("203.0.113.5", line);
        Assert.Contains("Server:MaxConnectionsPerAddress", line);
        _clock.Pass(TimeSpan.FromMinutes(1));
        Enter(gate, "203.0.113.5", 100);
        Assert.Equal(2, _log.Entries.Count);
    }

    [Fact]
    public void AddressesThatHaveGoneAreForgotten()
    {
        var gate = Gate(most: 0);
        var staying = gate.Enter(IPAddress.Parse("203.0.113.5"));
        Assert.NotNull(staying);

        for (var index = 0; index < 500; index++)
        {
            gate.Enter(new IPAddress([198, 51, (byte)(index / 250), (byte)(index % 250)]))!.Dispose();
        }

        Assert.Equal(501, gate.Remembered);
        _clock.Pass(TimeSpan.FromMinutes(2));
        gate.Enter(null)!.Dispose();
        Assert.Equal(1, gate.Remembered);
    }

    /// <summary>The game port itself: one too many is cut before it is answered, and gets in once another has gone.</summary>
    [Fact]
    public async Task TheGamePortTurnsOneTooManyAway()
    {
        var options = Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1", MaxConnections = 2 });
        using var server = new GameServerService(new FakePersistence(), options, TimeProvider.System, NullLoggerFactory.Instance);
        await server.StartAsync(CancellationToken.None);

        try
        {
            await using var first = new ProtocolClient();
            await using var second = new ProtocolClient();
            await using var third = new ProtocolClient();
            await first.ConnectAsync(server.BoundPort);
            await second.ConnectAsync(server.BoundPort);
            await third.ConnectRawAsync(server.BoundPort);
            Assert.True(await third.ClosedAsync());
            Assert.Null(server.Enter(IPAddress.Loopback)); // the browser's socket shares the count

            await first.DisposeAsync();
            IDisposable? place = null;
            Assert.True(SpinWait.SpinUntil(() => (place = server.Enter(IPAddress.Loopback)) is not null, TimeSpan.FromSeconds(10)));
            place!.Dispose();
        }
        finally
        {
            await server.StopAsync(CancellationToken.None);
        }
    }
}
