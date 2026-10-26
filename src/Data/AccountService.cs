using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace YPool.Data;

/// <summary>
/// Port of <c>login.Login</c>: accounts, password hashing and the session tokens the game server checks.
/// <list type="bullet">
/// <item>Passwords: PBKDF2-HMAC-SHA256, 120,000 iterations, 16-byte salt, 32-byte hash, stored as
/// <c>pbkdf2$iterations$SALTHEX$HASHHEX</c> (the Java format). Plaintext legacy passwords still verify and are
/// upgraded to a hash on the next login.</item>
/// <item>Session tokens: Java used the MD5 of the password; the port uses 128 random bits (same 32 hex
/// characters), valid for 24 hours (see docs/divergences.md).</item>
/// </list>
/// </summary>
public sealed class AccountService(IDbContextFactory<YPoolDbContext> factory, TimeProvider clock)
{
    public const string PasswordHashPrefix = "pbkdf2$";
    public const int PasswordHashIterations = 120_000;
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(24);
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    /// <summary>Legacy <c>isValidName</c> (letters, digits, '_' and '.'), plus the 32-character column limit.</summary>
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

    /// <summary>Legacy <c>newLoginDirect</c>: creates an active account and signs it in.</summary>
    public async Task<(AccountResult Result, SessionTicket? Ticket)> RegisterAsync(string? name, string? password, string ip,
        CancellationToken cancellationToken = default)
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

        if (await database.Accounts.AnyAsync(account => account.Name == name, cancellationToken))
        {
            return (AccountResult.NameTaken, null);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var token = NewSessionToken();
        database.Accounts.Add(new Account
        {
            Name = name!,
            CreatedAt = now,
            Status = AccountStatus.Active,
            PasswordHash = HashPassword(password!),
            SessionToken = token,
            SessionExpiresAt = now + SessionLifetime,
            Ip = ip,
            LastAccessAt = now,
            Avatar = 1,
        });

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Lost a race with another registration of the same name.
            if (await NameExistsAsync(name!, cancellationToken))
            {
                return (AccountResult.NameTaken, null);
            }

            throw;
        }

        return (AccountResult.Ok, new SessionTicket(name!, token));
    }

    /// <summary>Legacy <c>login</c>: checks the password and issues a new session token.</summary>
    public async Task<(AccountResult Result, SessionTicket? Ticket)> LoginAsync(string? name, string? password, string ip,
        CancellationToken cancellationToken = default)
    {
        name = name?.Trim();

        if (!IsValidName(name))
        {
            return (AccountResult.InvalidName, null);
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null)
        {
            return (AccountResult.UnknownUser, null);
        }

        if (!IsValidPassword(password))
        {
            return (AccountResult.InvalidPassword, null);
        }

        var status = CheckPasswordAndStatus(account, password!);

        if (status != AccountResult.Ok)
        {
            return (status, null);
        }

        if (!account.PasswordHash.StartsWith(PasswordHashPrefix, StringComparison.Ordinal))
        {
            account.PasswordHash = HashPassword(password!);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        account.SessionToken = NewSessionToken();
        account.SessionExpiresAt = now + SessionLifetime;
        account.Ip = ip;
        account.LastAccessAt = now;
        await database.SaveChangesAsync(cancellationToken);

        return (AccountResult.Ok, new SessionTicket(account.Name, account.SessionToken));
    }

    /// <summary>Legacy <c>changePassword</c>: also issues a new session token.</summary>
    public async Task<(AccountResult Result, SessionTicket? Ticket)> ChangePasswordAsync(string? name, string? currentPassword,
        string? newPassword, string ip, CancellationToken cancellationToken = default)
    {
        name = name?.Trim();

        if (!IsValidName(name))
        {
            return (AccountResult.InvalidName, null);
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var account = await database.Accounts.FirstOrDefaultAsync(candidate => candidate.Name == name, cancellationToken);

        if (account is null)
        {
            return (AccountResult.UnknownUser, null);
        }

        if (!IsValidPassword(currentPassword) || !IsValidPassword(newPassword))
        {
            return (AccountResult.InvalidPassword, null);
        }

        var status = CheckPasswordAndStatus(account, currentPassword!);

        if (status != AccountResult.Ok)
        {
            return (status, null);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        account.PasswordHash = HashPassword(newPassword!);
        account.SessionToken = NewSessionToken();
        account.SessionExpiresAt = now + SessionLifetime;
        account.Ip = ip;
        account.LastAccessAt = now;
        await database.SaveChangesAsync(cancellationToken);

        return (AccountResult.Ok, new SessionTicket(account.Name, account.SessionToken));
    }

    /// <summary>Legacy <c>logout</c>.</summary>
    public async Task<AccountResult> LogoutAsync(string name, string sessionToken, CancellationToken cancellationToken = default)
    {
        if (!await IsValidSessionAsync(name, sessionToken, cancellationToken))
        {
            return AccountResult.InvalidPassword;
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.Accounts.Where(account => account.Name == name)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.SessionToken, (string?)null), cancellationToken);

        return AccountResult.Ok;
    }

    /// <summary>Legacy <c>isValidCookie</c>: the token the game client presents must match and be unexpired.</summary>
    public async Task<bool> IsValidSessionAsync(string? name, string? sessionToken, CancellationToken cancellationToken = default)
    {
        if (!IsValidName(name) || string.IsNullOrEmpty(sessionToken))
        {
            return false;
        }

        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        var row = await database.Accounts.AsNoTracking().Where(account => account.Name == name)
            .Select(account => new { account.SessionToken, account.SessionExpiresAt }).FirstOrDefaultAsync(cancellationToken);

        if (row?.SessionToken is null || row.SessionToken == "0")
        {
            return false;
        }

        if (clock.GetUtcNow().UtcDateTime > row.SessionExpiresAt)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(row.SessionToken), System.Text.Encoding.UTF8.GetBytes(sessionToken));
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
            return stored == password;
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

    private static AccountResult CheckPasswordAndStatus(Account account, string password)
    {
        if (!VerifyPassword(password, account.PasswordHash))
        {
            return AccountResult.WrongPassword;
        }

        return account.Status switch
        {
            AccountStatus.Active => AccountResult.Ok,
            AccountStatus.Pending => AccountResult.ConfirmationPending,
            AccountStatus.Disabled => AccountResult.Disabled,
            _ => AccountResult.Error,
        };
    }

    private async Task<bool> NameExistsAsync(string name, CancellationToken cancellationToken)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        return await database.Accounts.AnyAsync(account => account.Name == name, cancellationToken);
    }

    private static string NewSessionToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
