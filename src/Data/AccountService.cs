using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace YPool.Data;

/// <summary>
/// Accounts, password hashing and the session tokens the game server checks.
/// <list type="bullet">
/// <item>Passwords: PBKDF2-HMAC-SHA256, 600,000 iterations, 16-byte salt, 32-byte hash, stored as
/// <c>pbkdf2$iterations$SALTHEX$HASHHEX</c> (the original's format, which had 120,000). Plaintext legacy passwords and hashes with
/// fewer iterations still verify, and are upgraded on the next login. New ones have to pass <see cref="PasswordRules"/>.</item>
/// <item>Session tokens: the original used the MD5 of the password; the port uses 128 random bits (same 32 hex
/// characters). Each screen that signs in has its own (<see cref="SignIn"/>), good for 24 hours from when it was last used
/// (see docs/divergences.md). The database has only its hash.</item>
/// </list>
/// </summary>
public sealed class AccountService(IDbContextFactory<YPoolDbContext> factory, TimeProvider clock)
{
    public const string PasswordHashPrefix = "pbkdf2$";
    public const int PasswordHashIterations = 600_000;

    /// <summary>How long a sign-in lasts after it was last used.</summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(24);

    /// <summary>The screens an account can be signed in on at once. One more, and the one unused for longest is signed out.</summary>
    public const int MostSignIns = 20;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    /// <summary>Checked when there is no such account, so that the answer takes as long as for a wrong password.</summary>
    private static readonly Lazy<string> NobodysHash = new(() => HashPassword(NewSessionToken()));

    /// <summary>One name at a time is written down: two that differ only in capitals must not slip past each other.</summary>
    private readonly SemaphoreSlim _naming = new(1);

    /// <summary>A valid user name: letters, digits, '_' and '.', within the 32-character column limit.</summary>
    public static bool IsValidName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > Account.NameMaxLength)
        {
            return false;
        }

        foreach (var character in name)
        {
            if (character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_' or '.')
            {
                continue;
            }

            return false;
        }

        return true;
    }

    public static bool IsValidPassword(string? password) => !string.IsNullOrEmpty(password);

    /// <summary>Creates an active account and signs it in.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="password">Its password (<see cref="PasswordRules"/>).</param>
    /// <param name="ip">Where its player is.</param>
    /// <param name="wantsCode">The screen can show a recovery code: the account gets one.</param>
    /// <param name="cancellationToken">They have gone.</param>
    public async Task<(AccountResult Result, SessionTicket? Ticket)> RegisterAsync(string? name, string? password, string ip,
        bool wantsCode = false, CancellationToken cancellationToken = default)
    {
        name = name?.Trim();

        if (!IsValidName(name))
        {
            return (AccountResult.InvalidName, null);
        }

        if (PasswordRules.Check(password, name!) is var check && check != AccountResult.Ok)
        {
            return (check, null);
        }

        if (await NameExistsAsync(name!, cancellationToken))
        {
            return (AccountResult.NameTaken, null);
        }

        var hash = HashPassword(password!);
        await _naming.WaitAsync(cancellationToken);

        try
        {
            return await AddAccountAsync(name!, hash, ip, wantsCode, cancellationToken);
        }
        finally
        {
            _naming.Release();
        }
    }

    private async Task<(AccountResult Result, SessionTicket? Ticket)> AddAccountAsync(string name, string passwordHash, string ip,
        bool wantsCode, CancellationToken cancellationToken)
    {
        if (await NameExistsAsync(name, cancellationToken))
        {
            return (AccountResult.NameTaken, null);
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var token = NewSessionToken();
        var code = wantsCode ? RecoveryCode.Create() : null;
        database.Accounts.Add(new Account
        {
            Name = name,
            CreatedAt = now,
            Status = AccountStatus.Active,
            PasswordHash = passwordHash,
            RecoveryHash = code is null ? null : RecoveryCode.Hash(code),
            Ip = ip,
            LastAccessAt = now,
            Avatar = 1,
        });

        database.SignIns.Add(new SignIn { Token = HashToken(token), Name = name, ExpiresAt = now + SessionLifetime });

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Lost a race with another registration of the same name.
            if (await NameExistsAsync(name, cancellationToken))
            {
                return (AccountResult.NameTaken, null);
            }

            throw;
        }

        return (AccountResult.Ok, new SessionTicket(name, token, code));
    }

    /// <summary>
    /// Checks the password and signs the screen in. The account's other screens stay signed in. One from before there were recovery codes gets
    /// its code now, if the screen can show it (<paramref name="wantsCode"/>).
    /// </summary>
    public async Task<(AccountResult Result, SessionTicket? Ticket)> LoginAsync(string? name, string? password, string ip,
        bool wantsCode = false, CancellationToken cancellationToken = default)
    {
        name = name?.Trim();

        if (!IsValidName(name))
        {
            return (AccountResult.InvalidName, null);
        }

        if (!IsValidPassword(password))
        {
            return (AccountResult.InvalidPassword, null);
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null)
        {
            VerifyPassword(password!, NobodysHash.Value);

            return (AccountResult.UnknownUser, null);
        }

        var status = CheckPasswordAndStatus(account, password!);

        if (status != AccountResult.Ok)
        {
            return (status, null);
        }

        if (IsOutdated(account.PasswordHash))
        {
            account.PasswordHash = HashPassword(password!);
        }

        string? code = null;

        if (wantsCode && account.RecoveryHash is null)
        {
            code = RecoveryCode.Create();
            account.RecoveryHash = RecoveryCode.Hash(code);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        account.Ip = ip;
        account.LastAccessAt = now;
        var token = NewSessionToken();
        var spare = await database.SignIns.Where(signIn => signIn.Name == account.Name).OrderByDescending(signIn => signIn.ExpiresAt)
            .Skip(MostSignIns - 1).ToListAsync(cancellationToken);
        database.SignIns.RemoveRange(spare);
        database.SignIns.Add(new SignIn { Token = HashToken(token), Name = account.Name, ExpiresAt = now + SessionLifetime });
        await database.SaveChangesAsync(cancellationToken);
        await database.SignIns.Where(signIn => signIn.Name == account.Name && signIn.ExpiresAt < now).ExecuteDeleteAsync(cancellationToken);

        return (AccountResult.Ok, new SessionTicket(account.Name, token, code));
    }

    /// <summary>
    /// Signs every screen out but the one that changes it, which gets a new token, and a new recovery code if it can show one
    /// (<paramref name="wantsCode"/>).
    /// </summary>
    public async Task<(AccountResult Result, SessionTicket? Ticket)> ChangePasswordAsync(string? name, string? currentPassword,
        string? newPassword, string ip, bool wantsCode = false, CancellationToken cancellationToken = default)
    {
        name = name?.Trim();

        if (!IsValidName(name))
        {
            return (AccountResult.InvalidName, null);
        }

        if (!IsValidPassword(currentPassword))
        {
            return (AccountResult.InvalidPassword, null);
        }

        if (PasswordRules.Check(newPassword, name!) is var check && check != AccountResult.Ok)
        {
            return (check, null);
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null)
        {
            VerifyPassword(currentPassword!, NobodysHash.Value);

            return (AccountResult.UnknownUser, null);
        }

        var status = CheckPasswordAndStatus(account, currentPassword!);

        if (status != AccountResult.Ok)
        {
            return (status, null);
        }

        return await ReplacePasswordAsync(database, account, newPassword!, ip, wantsCode, cancellationToken);
    }

    /// <summary>
    /// Another password for a player who has forgotten theirs: <paramref name="code"/> is their recovery code, which is good for this once. As
    /// <see cref="ChangePasswordAsync"/> otherwise.
    /// </summary>
    public async Task<(AccountResult Result, SessionTicket? Ticket)> ResetPasswordAsync(string? name, string? code, string? newPassword, string ip,
        bool wantsCode = false, CancellationToken cancellationToken = default)
    {
        name = name?.Trim();

        if (!IsValidName(name))
        {
            return (AccountResult.InvalidName, null);
        }

        if (PasswordRules.Check(newPassword, name!) is var check && check != AccountResult.Ok)
        {
            return (check, null);
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null || !RecoveryCode.Verify(code, account.RecoveryHash))
        {
            return (AccountResult.WrongRecoveryCode, null);
        }

        if (StatusOf(account) is var status && status != AccountResult.Ok)
        {
            return (status, null);
        }

        account.RecoveryHash = null;

        return await ReplacePasswordAsync(database, account, newPassword!, ip, wantsCode, cancellationToken);
    }

    private async Task<(AccountResult Result, SessionTicket? Ticket)> ReplacePasswordAsync(YPoolDbContext database, Account account, string newPassword,
        string ip, bool wantsCode, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        account.PasswordHash = HashPassword(newPassword);
        account.Ip = ip;
        account.LastAccessAt = now;
        var code = wantsCode ? RecoveryCode.Create() : null;
        account.RecoveryHash = code is null ? account.RecoveryHash : RecoveryCode.Hash(code);
        var token = NewSessionToken();
        database.SignIns.RemoveRange(await database.SignIns.Where(signIn => signIn.Name == account.Name).ToListAsync(cancellationToken));
        database.SignIns.Add(new SignIn { Token = HashToken(token), Name = account.Name, ExpiresAt = now + SessionLifetime });
        await database.SaveChangesAsync(cancellationToken);

        return (AccountResult.Ok, new SessionTicket(account.Name, token, code));
    }

    /// <summary>Signs one screen out.</summary>
    public async Task<AccountResult> LogoutAsync(string name, string sessionToken, CancellationToken cancellationToken = default)
    {
        var stored = HashToken(sessionToken);
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var gone = await database.SignIns.Where(signIn => signIn.Token == stored && signIn.Name == name).ExecuteDeleteAsync(cancellationToken);

        return gone > 0 ? AccountResult.Ok : AccountResult.InvalidPassword;
    }

    /// <summary>The token the game client shows is one of the account's and hasn't run out. That is using it (<see cref="KeepSignedInAsync"/>).</summary>
    public Task<bool> IsValidSessionAsync(string? name, string? sessionToken, CancellationToken cancellationToken = default) =>
        KeepSignedInAsync(name, sessionToken, cancellationToken);

    /// <summary>A sign-in is in use: it lasts <see cref="SessionLifetime"/> from now. False if there is none like it, or it has run out.</summary>
    public async Task<bool> KeepSignedInAsync(string? name, string? sessionToken, CancellationToken cancellationToken = default)
    {
        if (!IsValidName(name) || string.IsNullOrEmpty(sessionToken))
        {
            return false;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var until = now + SessionLifetime;
        var stored = HashToken(sessionToken);
        await using var database = await factory.CreateDbContextAsync(cancellationToken);

        return await database.SignIns.Where(signIn => signIn.Token == stored && signIn.Name == name && signIn.ExpiresAt >= now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(signIn => signIn.ExpiresAt, until), cancellationToken) > 0;
    }

    /// <summary>The address the account's player last signed in from, or null if there is no such account.</summary>
    public async Task<string?> LastAddressAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);

        return await database.Accounts.Where(account => account.Name == name).Select(account => account.Ip).FirstOrDefaultAsync(cancellationToken);
    }

    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, PasswordHashIterations, HashAlgorithmName.SHA256, HashBytes);

        return $"{PasswordHashPrefix}{PasswordHashIterations}${Convert.ToHexString(salt)}${Convert.ToHexString(hash)}";
    }

    /// <summary>Verifies against a PBKDF2 hash, or compares a legacy plaintext password.</summary>
    public static bool VerifyPassword(string password, string stored)
    {
        if (!stored.StartsWith(PasswordHashPrefix, StringComparison.Ordinal))
        {
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(password));
        }

        var parts = stored.Split('$');

        if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations) || iterations <= 0)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromHexString(parts[2]);
            var expected = Convert.FromHexString(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Stored as it is, or with fewer iterations than a new one gets.</summary>
    private static bool IsOutdated(string stored) =>
        !stored.StartsWith(PasswordHashPrefix, StringComparison.Ordinal)
        || (stored.Split('$') is [_, var iterations, ..] && int.TryParse(iterations, out var count) && count < PasswordHashIterations);

    private static AccountResult CheckPasswordAndStatus(Account account, string password)
    {
        if (!VerifyPassword(password, account.PasswordHash))
        {
            return AccountResult.WrongPassword;
        }

        return StatusOf(account);
    }

    private static AccountResult StatusOf(Account account) =>
        account.Status switch
        {
            AccountStatus.Active => AccountResult.Ok,
            AccountStatus.Pending => AccountResult.ConfirmationPending,
            AccountStatus.Disabled => AccountResult.Disabled,
            _ => AccountResult.Error,
        };

    /// <summary>There is an account of that name, whatever its capitals: nobody can pass for <c>Bob</c> as <c>bob</c>.</summary>
    private async Task<bool> NameExistsAsync(string name, CancellationToken cancellationToken)
    {
        var small = name.ToLowerInvariant();
        await using var database = await factory.CreateDbContextAsync(cancellationToken);

        return await database.Accounts.AnyAsync(account => account.Name.ToLower() == small, cancellationToken);
    }

    /// <summary>A token is as good as random, so one quick hash is enough: there is nothing to guess.</summary>
    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string NewSessionToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
