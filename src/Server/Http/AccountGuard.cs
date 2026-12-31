using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Data;
using YPool.Server.Net;
using YPool.Server.Rooms;

namespace YPool.Server.Http;

/// <summary>
/// Keeps passwords from being guessed, and accounts from being made by the thousand:
/// <list type="bullet">
/// <item>Ten wrong passwords for an account from one address; then one more every three minutes.</item>
/// <item>So many wrong ones from one address, for whatever accounts, and so many new accounts from it, an hour (<see cref="ServerOptions"/>).</item>
/// <item>A hundred wrong ones for an account from everywhere, an hour. Its player isn't shut out by that where they signed in last.</item>
/// <item>Half of the computer's processors check passwords at once at most, as each check is slow on purpose.</item>
/// </list>
/// A try counts as wrong until it turns out right, so that many at once are no way round it. Programs on this computer have no limit for their
/// address: a reverse proxy here brings everybody.
/// </summary>
public sealed class AccountGuard(IOptions<ServerOptions> options, AccountService accounts, TimeProvider clock, ILogger<AccountGuard> log) : IDisposable
{
    /// <summary>Wrong passwords for one account from one address, and how long until as many are allowed again.</summary>
    internal const int MostForOne = 10;

    /// <summary>Wrong passwords for one account from everywhere, an hour.</summary>
    internal const int MostForAccount = 100;

    private static readonly TimeSpan ForOneOver = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    private readonly Lock _lock = new();
    private readonly long _start = clock.GetTimestamp();
    private readonly Allowance<(string Name, IPAddress Address)> _forOne = new(MostForOne, ForOneOver);
    private readonly Allowance<string> _forAccount = new(MostForAccount, Hour);
    private readonly Allowance<IPAddress> _forAddress = new(options.Value.MaxWrongPasswordsPerAddress, Hour);
    private readonly Allowance<IPAddress> _newAccounts = new(options.Value.MaxNewAccountsPerAddress, Hour);
    private readonly SemaphoreSlim _checks = new(Math.Max(1, Environment.ProcessorCount / 2));
    private TimeSpan _logAt;
    private TimeSpan _warnAt;

    /// <summary>How long a password waits for its turn to be checked before the player is told that the server is busy.</summary>
    internal TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(10);

    private TimeSpan Now => clock.GetElapsedTime(_start);

    /// <summary>
    /// Somebody gives a password for an account. The try is to be disposed when it is over; it counts as a wrong one if
    /// <see cref="PasswordTry.WasWrong"/> has been called. Or how long they have to wait for the next one.
    /// </summary>
    /// <param name="name">The account.</param>
    /// <param name="address">Where they are; null if that isn't known.</param>
    /// <param name="cancellationToken">They have gone.</param>
    public async Task<(PasswordTry? Try, TimeSpan Wait)> TryPasswordAsync(string name, IPAddress? address, CancellationToken cancellationToken = default)
    {
        // Somebody who is shut out isn't looked up in the database.
        TimeSpan wait;
        bool isAccountFull;

        lock (_lock)
        {
            wait = WaitOf(name, address, Now, out isAccountFull);
        }

        var isAtHome = wait == TimeSpan.Zero && isAccountFull && await IsWhereLastSeenAsync(name, address, cancellationToken);

        lock (_lock)
        {
            var now = Now;
            wait = WaitOf(name, address, now, out isAccountFull);

            if (wait == TimeSpan.Zero && isAccountFull && !isAtHome)
            {
                wait = _forAccount.Wait(name, now);
            }

            if (wait == TimeSpan.Zero)
            {
                _forOne.Take((name, address ?? IPAddress.None), now);
                _forAccount.Take(name, now);

                if (address is not null && NetworkAddress.KeyOf(address) is { } key)
                {
                    _forAddress.Take(key, now);
                }

                return (new PasswordTry(this, name, address), TimeSpan.Zero);
            }

            if (now < _logAt)
            {
                return (null, wait);
            }

            _logAt = now + TimeSpan.FromMinutes(1);
        }

        log.LogWarning("Too many wrong passwords, now for {Name} from {Address}: no more are checked for a while", name, address);

        return (null, wait);
    }

    /// <summary>How long until this address may make another account.</summary>
    public TimeSpan WaitForNewAccount(IPAddress? address)
    {
        lock (_lock)
        {
            return address is not null && NetworkAddress.KeyOf(address) is { } key ? _newAccounts.Wait(key, Now) : TimeSpan.Zero;
        }
    }

    /// <summary>This address has made an account.</summary>
    public void CountNewAccount(IPAddress? address)
    {
        lock (_lock)
        {
            if (address is not null && NetworkAddress.KeyOf(address) is { } key)
            {
                _newAccounts.Take(key, Now);
            }
        }
    }

    /// <summary>Waits for a turn to work on a password: to be disposed when that is done. Null if the server is too busy.</summary>
    public async Task<IDisposable?> TakeTurnAsync(CancellationToken cancellationToken = default) =>
        await _checks.WaitAsync(Patience, cancellationToken) ? new Turn(_checks) : null;

    /// <summary>A password has come in from there without encryption: said in the log once an hour, if it came over the internet.</summary>
    public void WarnOfOpenPassword(IPAddress? address)
    {
        if (address is null || !NetworkAddress.IsPublic(address))
        {
            return;
        }

        lock (_lock)
        {
            if (Now < _warnAt)
            {
                return;
            }

            _warnAt = Now + Hour;
        }

        log.LogWarning("Passwords come in over the internet without encryption, where others can read them. Set up HTTPS (see the README)");
    }

    public void Dispose() => _checks.Dispose();

    private void Finish(string name, IPAddress? address, bool wasWrong, bool wasRight)
    {
        lock (_lock)
        {
            var now = Now;

            if (!wasWrong)
            {
                _forAccount.GiveBack(name, now);
                _forOne.GiveBack((name, address ?? IPAddress.None), now);

                if (address is not null && NetworkAddress.KeyOf(address) is { } key)
                {
                    _forAddress.GiveBack(key, now);
                }
            }

            if (wasRight)
            {
                _forOne.Renew((name, address ?? IPAddress.None));
            }
        }
    }

    /// <summary>Under the lock: what the address has to wait. Whether the account has had too many from everywhere is said apart.</summary>
    private TimeSpan WaitOf(string name, IPAddress? address, TimeSpan now, out bool isAccountFull)
    {
        isAccountFull = _forAccount.Wait(name, now) > TimeSpan.Zero;
        var forOne = _forOne.Wait((name, address ?? IPAddress.None), now);
        var forAddress = address is not null && NetworkAddress.KeyOf(address) is { } key ? _forAddress.Wait(key, now) : TimeSpan.Zero;

        return forOne > forAddress ? forOne : forAddress;
    }

    private async Task<bool> IsWhereLastSeenAsync(string name, IPAddress? address, CancellationToken cancellationToken) =>
        address is not null && IPAddress.TryParse(await accounts.LastAddressAsync(name, cancellationToken), out var last)
        && Equals(NetworkAddress.KeyOf(last), NetworkAddress.KeyOf(address));

    private sealed class Turn(SemaphoreSlim checks) : IDisposable
    {
        private int _over;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _over, 1) == 0)
            {
                checks.Release();
            }
        }
    }

    /// <summary>One password given for an account.</summary>
    public sealed class PasswordTry(AccountGuard guard, string name, IPAddress? address) : IDisposable
    {
        private bool _wasWrong;
        private bool _wasRight;
        private int _over;

        public void WasWrong() => _wasWrong = true;

        /// <summary>The player knows the password: earlier slips no longer count.</summary>
        public void WasRight() => _wasRight = true;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _over, 1) == 0)
            {
                guard.Finish(name, address, _wasWrong, _wasRight);
            }
        }
    }
}
