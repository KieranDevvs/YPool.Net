using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Xunit;
using YPool.Data;
using YPool.Data.Tests;
using YPool.Server.Http;
using YPool.Server.Net;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>How many wrong passwords and new accounts the server takes, from one address and for one account.</summary>
public sealed class AccountGuardTests : IClassFixture<SqliteFixture>, IDisposable
{
    private readonly SettableClock _clock = new();
    private readonly WrittenLog _log = new();
    private readonly AccountService _accounts;
    private AccountGuard _guard;

    public AccountGuardTests(SqliteFixture database)
    {
        _accounts = new AccountService(database.Factory, database.Clock);
        _guard = Guard(new ServerOptions());
    }

    public void Dispose() => _guard.Dispose();

    private AccountGuard Guard(ServerOptions options) => new(Options.Create(options), _accounts, _clock, _log) { Patience = TimeSpan.FromMilliseconds(20) };

    /// <summary>So many wrong passwords: how many of them were looked at.</summary>
    private async Task<int> GuessAsync(string name, string address, int count)
    {
        var looked = 0;

        for (var i = 0; i < count; i++)
        {
            using var attempt = (await _guard.TryPasswordAsync(name, IPAddress.Parse(address))).Try;
            attempt?.WasWrong();
            looked += attempt is null ? 0 : 1;
        }

        return looked;
    }

    [Fact]
    public async Task TenForAnAccountFromOneAddressThenOneEveryThreeMinutes()
    {
        Assert.Equal(10, await GuessAsync("ann", "203.0.113.5", 50));
        Assert.Equal(TimeSpan.FromMinutes(3), (await _guard.TryPasswordAsync("ann", IPAddress.Parse("203.0.113.5"))).Wait);
        Assert.Equal(10, await GuessAsync("ann", "203.0.113.6", 50));
        Assert.Equal(10, await GuessAsync("ben", "203.0.113.5", 50));

        _clock.Pass(TimeSpan.FromMinutes(3.01));
        Assert.Equal(1, await GuessAsync("ann", "203.0.113.5", 50));
        _clock.Pass(TimeSpan.FromHours(5));
        Assert.Equal(10, await GuessAsync("ann", "203.0.113.5", 50));

        // Said once a minute at most, without the password.
        Assert.Equal(3, _log.Entries.Count);
    }

    [Fact]
    public async Task TheRightPasswordCostsNothingAndForgivesTheSlips()
    {
        for (var i = 0; i < 300; i++)
        {
            using var attempt = (await _guard.TryPasswordAsync("cat", IPAddress.Parse("203.0.113.5"))).Try;
            attempt!.WasRight();
        }

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(9, await GuessAsync("cat", "203.0.113.5", 9));
            using var attempt = (await _guard.TryPasswordAsync("cat", IPAddress.Parse("203.0.113.5"))).Try;
            attempt!.WasRight();
        }
    }

    [Fact]
    public async Task TriesThatArentOverCount()
    {
        var tries = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => _guard.TryPasswordAsync("dan", IPAddress.Parse("203.0.113.5"))));
        Assert.Equal(10, tries.Count(one => one.Try is not null));

        // One that came to nothing, because the player went or the server was busy, doesn't. However often it ends.
        tries[0].Try!.Dispose();
        tries[0].Try!.Dispose();
        Assert.Equal(1, await GuessAsync("dan", "203.0.113.5", 5));
    }

    [Fact]
    public async Task OneAddressHasAHundredAnHourForAllAccounts()
    {
        var looked = 0;

        for (var i = 0; i < 50; i++)
        {
            // An IPv6 home has a whole network of addresses.
            looked += await GuessAsync($"user{i}", $"2001:db8:1:2::{i:x}", 5);
        }

        Assert.Equal(100, looked);
        Assert.Equal(1, await GuessAsync("user0", "2001:db8:1:3::1", 1));

        // A proxy on this computer brings everybody.
        for (var i = 0; i < 50; i++)
        {
            Assert.Equal(5, await GuessAsync($"user{i}", "127.0.0.1", 5));
        }
    }

    [Fact]
    public async Task NoLimitForAnAddressWithZero()
    {
        _guard.Dispose();
        _guard = Guard(new ServerOptions { MaxWrongPasswordsPerAddress = 0, MaxNewAccountsPerAddress = 0 });

        for (var i = 0; i < 50; i++)
        {
            Assert.Equal(5, await GuessAsync($"user{i}", "203.0.113.5", 5));
            _guard.CountNewAccount(IPAddress.Parse("203.0.113.5"));
        }

        Assert.Equal(TimeSpan.Zero, _guard.WaitForNewAccount(IPAddress.Parse("203.0.113.5")));
    }

    /// <summary>Many computers guess at one account. That mustn't keep its player out, where they were last.</summary>
    [Fact]
    public async Task ABotnetHasAHundredAnHourAndThePlayerStillComesIn()
    {
        await _accounts.RegisterAsync("eve", "cue-tip-0", "198.51.100.7");
        var looked = 0;

        for (var i = 1; i <= 50; i++)
        {
            looked += await GuessAsync("eve", $"203.0.113.{i}", 5);
        }

        Assert.Equal(100, looked);
        Assert.Equal(0, await GuessAsync("eve", "192.0.2.1", 1));

        using var attempt = (await _guard.TryPasswordAsync("eve", IPAddress.Parse("198.51.100.7"))).Try;
        Assert.NotNull(attempt);
        attempt.WasRight();
        Assert.Equal(10, await GuessAsync("eve", "198.51.100.7", 50) + 1);
    }

    [Fact]
    public void ThirtyNewAccountsAnHour()
    {
        var address = IPAddress.Parse("203.0.113.5");
        var made = 0;

        while (made < 100 && _guard.WaitForNewAccount(address) == TimeSpan.Zero)
        {
            _guard.CountNewAccount(address);
            made++;
        }

        Assert.Equal(30, made);
        Assert.Equal(2, _guard.WaitForNewAccount(address).TotalMinutes, 3);
        Assert.Equal(TimeSpan.Zero, _guard.WaitForNewAccount(IPAddress.Parse("203.0.113.6")));
        Assert.Equal(TimeSpan.Zero, _guard.WaitForNewAccount(IPAddress.Loopback));
        Assert.Equal(TimeSpan.Zero, _guard.WaitForNewAccount(null));
        _clock.Pass(TimeSpan.FromMinutes(2.01));
        Assert.Equal(TimeSpan.Zero, _guard.WaitForNewAccount(address));
    }

    [Fact]
    public async Task HalfTheProcessorsWorkOnPasswords()
    {
        var turns = await Task.WhenAll(Enumerable.Range(0, Environment.ProcessorCount * 2).Select(_ => _guard.TakeTurnAsync()));
        Assert.Equal(Math.Max(1, Environment.ProcessorCount / 2), turns.Count(turn => turn is not null));
        turns.First(turn => turn is not null)!.Dispose();
        Assert.NotNull(await _guard.TakeTurnAsync());
    }

    [Fact]
    public void WhoeverHasAllOfTheirsIsForgotten()
    {
        var allowance = new Allowance<int>(10, TimeSpan.FromHours(1));

        for (var i = 0; i < 1000; i++)
        {
            allowance.Take(i, TimeSpan.Zero);
        }

        allowance.Take(0, TimeSpan.FromMinutes(7));
        Assert.Equal(1, allowance.Remembered);
    }

    [Fact]
    public void AnOpenPasswordFromTheInternetIsSaidOnceAnHour()
    {
        foreach (var address in new[] { "127.0.0.1", "10.0.0.1", "172.20.0.1", "192.168.1.5", "::1", "fe80::1", "fd00::1", "::ffff:192.168.1.5" })
        {
            _guard.WarnOfOpenPassword(IPAddress.Parse(address));
        }

        _guard.WarnOfOpenPassword(null);
        Assert.Empty(_log.Entries);

        for (var i = 0; i < 5; i++)
        {
            _guard.WarnOfOpenPassword(IPAddress.Parse("203.0.113.5"));
        }

        Assert.Single(_log.Entries);
        Assert.True(NetworkAddress.IsPublic(IPAddress.Parse("172.32.0.1")));
        Assert.True(NetworkAddress.IsPublic(IPAddress.Parse("2001:db8::1")));
    }
}
