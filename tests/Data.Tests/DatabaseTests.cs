using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace YPool.Data.Tests;

/// <summary>The data layer against a real database; every provider runs the same tests.</summary>
public abstract class DatabaseTests<TFixture>(TFixture database) : IClassFixture<TFixture>
    where TFixture : DatabaseFixture
{
    private AccountService Accounts => new(database.Factory, database.Clock);

    private PoolStore Store => new(database.Factory);

    private void RequireDatabase() => Skip.IfNot(database.Available, database.SkipReason);

    [SkippableFact]
    public async Task MigrateCreatesTheDatabaseAndSeedsTheRoomsOnce()
    {
        RequireDatabase();
        Assert.False(database.ExistedBeforeMigrate);
        Assert.True(await database.DatabaseExistsAsync());
        await DataServiceCollectionExtensions.MigrateAsync(database.Factory); // idempotent
        await using var context = await database.Factory.CreateDbContextAsync();
        Assert.Equal(277, await context.PoolRooms.CountAsync());
        Assert.Equal(15, await context.PoolRooms.CountAsync(room => room.IsPublic));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());

        var rooms = await Store.LoadRoomsAsync();
        Assert.Equal(33, rooms.ToList().FindIndex(room => room.Name == "beginner_lounge"));
    }

    [SkippableFact]
    public async Task RegisterLoginChangePasswordAndSessions()
    {
        RequireDatabase();
        var (result, ticket) = await Accounts.RegisterAsync("alice", "cue-tip-1", "10.0.0.1");
        Assert.Equal(AccountResult.Ok, result);
        Assert.Equal(32, ticket!.SessionToken.Length);
        Assert.Equal(AccountResult.NameTaken, (await Accounts.RegisterAsync("alice", "cue-tip-3", "10.0.0.1")).Result);
        Assert.Equal(AccountResult.InvalidName, (await Accounts.RegisterAsync("bad name!", "x", "10.0.0.1")).Result);
        Assert.Equal(AccountResult.InvalidName, (await Accounts.RegisterAsync(new string('a', 33), "x", "10.0.0.1")).Result);
        Assert.Equal(AccountResult.InvalidPassword, (await Accounts.RegisterAsync("bob", "", "10.0.0.1")).Result);

        Assert.True(await Accounts.IsValidSessionAsync("alice", ticket.SessionToken));
        Assert.False(await Accounts.IsValidSessionAsync("alice", "nope"));

        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("alice", "wrong", "10.0.0.2")).Result);
        Assert.Equal(AccountResult.UnknownUser, (await Accounts.LoginAsync("nobody", "cue-tip-1", "10.0.0.2")).Result);
        var (loginResult, login) = await Accounts.LoginAsync(" alice ", "cue-tip-1", "10.0.0.2");
        Assert.Equal(AccountResult.Ok, loginResult);
        Assert.True(await Accounts.IsValidSessionAsync("alice", ticket.SessionToken)); // another screen's
        Assert.True(await Accounts.IsValidSessionAsync("alice", login!.SessionToken));

        database.Clock.Advance(TimeSpan.FromHours(25));
        Assert.False(await Accounts.IsValidSessionAsync("alice", login.SessionToken)); // expired

        var (changed, newTicket) = await Accounts.ChangePasswordAsync("alice", "cue-tip-1", "cue-tip-2", "10.0.0.3");
        Assert.Equal(AccountResult.Ok, changed);
        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("alice", "cue-tip-1", "10.0.0.3")).Result);
        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("alice", "cue-tip-2", "10.0.0.3")).Result);
        Assert.Equal(AccountResult.Ok, await Accounts.LogoutAsync("alice", (await Accounts.LoginAsync("alice", "cue-tip-2", "1.1.1.1")).Ticket!.SessionToken));
        _ = newTicket;
    }

    [SkippableFact]
    public async Task EachScreenHasItsOwnSignInWhichLastsWhileItIsUsed()
    {
        RequireDatabase();
        var phone = (await Accounts.RegisterAsync("grace", "cue-tip-0", "10.0.0.1")).Ticket!.SessionToken;
        var desk = (await Accounts.LoginAsync("grace", "cue-tip-0", "10.0.0.2")).Ticket!.SessionToken;
        Assert.NotEqual(phone, desk);
        await Accounts.RegisterAsync("grace2", "cue-tip-0", "10.0.0.2");
        Assert.False(await Accounts.IsValidSessionAsync("grace2", desk)); // somebody else's

        // The desk is used every ten hours, the phone isn't.
        for (var i = 0; i < 5; i++)
        {
            database.Clock.Advance(TimeSpan.FromHours(10));
            Assert.True(await Accounts.KeepSignedInAsync("grace", desk));
        }

        Assert.False(await Accounts.KeepSignedInAsync("grace", phone));
        Assert.True(await Accounts.IsValidSessionAsync("grace", desk));

        // Signing one screen out leaves the others.
        var tablet = (await Accounts.LoginAsync("grace", "cue-tip-0", "10.0.0.3")).Ticket!.SessionToken;
        Assert.Equal(AccountResult.Ok, await Accounts.LogoutAsync("grace", desk));
        Assert.Equal(AccountResult.InvalidPassword, await Accounts.LogoutAsync("grace", desk));
        Assert.False(await Accounts.IsValidSessionAsync("grace", desk));
        Assert.True(await Accounts.IsValidSessionAsync("grace", tablet));

        // Another password signs them all out but the one that chose it.
        var laptop = (await Accounts.ChangePasswordAsync("grace", "cue-tip-0", "cue-tip-2", "10.0.0.4")).Ticket!.SessionToken;
        Assert.False(await Accounts.IsValidSessionAsync("grace", tablet));
        Assert.True(await Accounts.IsValidSessionAsync("grace", laptop));
    }

    [SkippableFact]
    public async Task TheScreenUnusedForLongestIsSignedOutWhenThereAreTooMany()
    {
        RequireDatabase();
        var tokens = new List<string> { (await Accounts.RegisterAsync("henry", "cue-tip-0", "10.0.0.1")).Ticket!.SessionToken };

        while (tokens.Count < AccountService.MostSignIns)
        {
            database.Clock.Advance(TimeSpan.FromMinutes(1));
            tokens.Add((await Accounts.LoginAsync("henry", "cue-tip-0", "10.0.0.1")).Ticket!.SessionToken);
        }

        database.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(await Accounts.KeepSignedInAsync("henry", tokens[0]));
        database.Clock.Advance(TimeSpan.FromMinutes(1));
        var last = (await Accounts.LoginAsync("henry", "cue-tip-0", "10.0.0.1")).Ticket!.SessionToken;

        Assert.False(await Accounts.IsValidSessionAsync("henry", tokens[1]));
        Assert.All([tokens[0], .. tokens.Skip(2), last], token => Assert.True(Accounts.IsValidSessionAsync("henry", token).Result));

        // What has run out goes at the next sign-in.
        database.Clock.Advance(TimeSpan.FromHours(25));
        await Accounts.LoginAsync("henry", "cue-tip-0", "10.0.0.1");
        await using var context = await database.Factory.CreateDbContextAsync();
        Assert.Equal(1, await context.SignIns.CountAsync(signIn => signIn.Name == "henry"));
    }

    [SkippableFact]
    public async Task ALaterLoginToARoomEndsTheEarlierOnesRightToComeBack()
    {
        RequireDatabase();
        await Accounts.RegisterAsync("iris", "cue-tip-0", "10.0.0.1");
        var first = await Store.EnterRoomAsync("iris", "beginner_lounge", 0);
        Assert.Equal(first, await Store.EnterRoomAsync("iris", "beginner_lounge", first!.Value));
        var second = await Store.EnterRoomAsync("iris", "beginner_lounge", 0);
        Assert.True(second > first);
        Assert.Null(await Store.EnterRoomAsync("iris", "beginner_lounge", first.Value));
        Assert.Equal(second, await Store.EnterRoomAsync("iris", "beginner_lounge", second!.Value));

        // Another room has its own.
        Assert.Equal(1, await Store.EnterRoomAsync("iris", "advanced_lounge", 0));
    }

    [SkippableFact]
    public async Task AForgottenPasswordIsReplacedWithTheRecoveryCode()
    {
        RequireDatabase();
        var ticket = (await Accounts.RegisterAsync("leo", "cue-tip-0", "10.0.0.1", wantsCode: true)).Ticket!;
        var code = ticket.RecoveryCode!;
        Assert.Matches("^([0-9A-HJKMNP-TV-Z]{5}-){3}[0-9A-HJKMNP-TV-Z]{5}$", code);
        Assert.Null((await Accounts.LoginAsync("leo", "cue-tip-0", "10.0.0.1", wantsCode: true)).Ticket!.RecoveryCode); // shown once

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            var stored = (await context.Accounts.AsNoTracking().SingleAsync(account => account.Name == "leo")).RecoveryHash!;
            Assert.DoesNotContain(code.Replace("-", ""), stored);
            Assert.Equal(AccountResult.WrongRecoveryCode, (await Accounts.ResetPasswordAsync("leo", stored, "cue-tip-1", "10.0.0.2")).Result);
        }

        Assert.Equal(AccountResult.WrongRecoveryCode, (await Accounts.ResetPasswordAsync("leo", "", "cue-tip-1", "10.0.0.2")).Result);
        Assert.Equal(AccountResult.WrongRecoveryCode, (await Accounts.ResetPasswordAsync("leo", RecoveryCode.Create(), "cue-tip-1", "10.0.0.2")).Result);
        Assert.Equal(AccountResult.WrongRecoveryCode, (await Accounts.ResetPasswordAsync("nobody", code, "cue-tip-1", "10.0.0.2")).Result);
        Assert.Equal(AccountResult.PasswordTooShort, (await Accounts.ResetPasswordAsync("leo", code, "short", "10.0.0.2")).Result);

        // As it is copied from paper.
        var typed = code.ToLowerInvariant().Replace("-", " ").Replace('0', 'o').Replace('1', 'l');
        var (result, reset) = await Accounts.ResetPasswordAsync(" leo ", typed, "cue-tip-1", "10.0.0.2", wantsCode: true);
        Assert.Equal(AccountResult.Ok, result);
        Assert.True(await Accounts.IsValidSessionAsync("leo", reset!.SessionToken));
        Assert.False(await Accounts.IsValidSessionAsync("leo", ticket.SessionToken));
        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("leo", "cue-tip-0", "10.0.0.2")).Result);
        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("leo", "cue-tip-1", "10.0.0.2")).Result);

        // Each is good for once. Another password brings another too.
        Assert.Equal(AccountResult.WrongRecoveryCode, (await Accounts.ResetPasswordAsync("leo", code, "cue-tip-2", "10.0.0.2")).Result);
        var changed = (await Accounts.ChangePasswordAsync("leo", "cue-tip-1", "cue-tip-2", "10.0.0.2", wantsCode: true)).Ticket!;
        Assert.Equal(AccountResult.WrongRecoveryCode, (await Accounts.ResetPasswordAsync("leo", reset.RecoveryCode, "cue-tip-3", "10.0.0.2")).Result);

        // A screen that can't show a new one doesn't get one, and the used one is gone all the same.
        Assert.Null((await Accounts.ResetPasswordAsync("leo", changed.RecoveryCode, "cue-tip-3", "10.0.0.2")).Ticket!.RecoveryCode);
        Assert.Equal(AccountResult.WrongRecoveryCode, (await Accounts.ResetPasswordAsync("leo", changed.RecoveryCode, "cue-tip-4", "10.0.0.2")).Result);

        // So does an account from before there were codes, the next time it signs in where one can be shown.
        Assert.Null((await Accounts.LoginAsync("leo", "cue-tip-3", "10.0.0.2")).Ticket!.RecoveryCode);
        Assert.NotNull((await Accounts.LoginAsync("leo", "cue-tip-3", "10.0.0.2", wantsCode: true)).Ticket!.RecoveryCode);
    }

    [SkippableFact]
    public async Task ARecoveryCodeDoesntOpenADisabledAccount()
    {
        RequireDatabase();
        var code = (await Accounts.RegisterAsync("mona", "cue-tip-0", "10.0.0.1", wantsCode: true)).Ticket!.RecoveryCode;

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            (await context.Accounts.SingleAsync(account => account.Name == "mona")).Status = AccountStatus.Disabled;
            await context.SaveChangesAsync();
        }

        Assert.Equal(AccountResult.Disabled, (await Accounts.ResetPasswordAsync("mona", code, "cue-tip-1", "10.0.0.1")).Result);
    }

    [SkippableFact]
    public async Task TheDatabaseHasNoTokenThatSignsAnybodyIn()
    {
        RequireDatabase();
        var token = (await Accounts.RegisterAsync("judy", "cue-tip-0", "10.0.0.7")).Ticket!.SessionToken;
        await using var context = await database.Factory.CreateDbContextAsync();
        var stored = (await context.SignIns.AsNoTracking().SingleAsync(signIn => signIn.Name == "judy")).Token;

        Assert.NotEqual(token, stored);
        Assert.False(await Accounts.IsValidSessionAsync("judy", stored));
        Assert.True(await Accounts.IsValidSessionAsync("judy", token));
        Assert.Equal("10.0.0.7", await Accounts.LastAddressAsync("judy"));
        Assert.Null(await Accounts.LastAddressAsync("nobody"));
    }

    /// <summary>A hash that was strong enough once becomes one that is now, as its player signs in.</summary>
    [SkippableFact]
    public async Task AWeakerHashIsUpgraded()
    {
        RequireDatabase();
        const string javaHash = "pbkdf2$120000$031425364758697A8B9CADBECFE0F102$6978C49D7DC2A18406C3ADF0C32CED59BF9C530E5EFF8C6EB9CBA29496451D07";

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            context.Accounts.Add(new Account { Name = "kate", PasswordHash = javaHash, Status = AccountStatus.Active });
            await context.SaveChangesAsync();
        }

        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("kate", "s3cret", "1.2.3.4")).Result);
        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("kate", "s3cret!", "1.2.3.4")).Result);

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            Assert.StartsWith("pbkdf2$600000$", (await context.Accounts.SingleAsync(account => account.Name == "kate")).PasswordHash);
        }

        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("kate", "s3cret!", "1.2.3.4")).Result);
    }

    [SkippableFact]
    public async Task LegacyPasswordsVerifyAndPlaintextIsUpgraded()
    {
        RequireDatabase();
        // Produced by the original server's password hashing (PBKDF2WithHmacSHA256) for "s3cret!".
        const string javaHash = "pbkdf2$120000$031425364758697A8B9CADBECFE0F102$6978C49D7DC2A18406C3ADF0C32CED59BF9C530E5EFF8C6EB9CBA29496451D07";
        Assert.True(AccountService.VerifyPassword("s3cret!", javaHash));
        Assert.False(AccountService.VerifyPassword("s3cret", javaHash));

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            context.Accounts.Add(new Account { Name = "oldtimer", PasswordHash = "plain", Status = AccountStatus.Active });
            context.Accounts.Add(new Account { Name = "pending", PasswordHash = javaHash, Status = AccountStatus.Pending });
            context.Accounts.Add(new Account { Name = "disabled", PasswordHash = javaHash, Status = AccountStatus.Disabled });
            await context.SaveChangesAsync();
        }

        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("oldtimer", "plain", "1.2.3.4")).Result);

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            var stored = (await context.Accounts.SingleAsync(account => account.Name == "oldtimer")).PasswordHash;
            Assert.StartsWith("pbkdf2$600000$", stored);
            Assert.True(AccountService.VerifyPassword("plain", stored));
        }

        Assert.Equal(AccountResult.ConfirmationPending, (await Accounts.LoginAsync("pending", "s3cret!", "1.2.3.4")).Result);
        Assert.Equal(AccountResult.Disabled, (await Accounts.LoginAsync("disabled", "s3cret!", "1.2.3.4")).Result);
    }

    [SkippableFact]
    public async Task PoolProfilesResultsBansAndPreferences()
    {
        RequireDatabase();
        await Accounts.RegisterAsync("carol", "cue-tip-0", "10.1.1.1");
        await Accounts.RegisterAsync("dave", "cue-tip-0", "10.1.1.1");
        Assert.Null(await Store.LoadPlayerAsync("nobody", "1.1.1.1"));

        var first = (await Store.LoadPlayerAsync("carol", "10.9.9.9"))!;
        Assert.Equal((1200, 0, (byte)1, null as BanSnapshot), (first.Rating, first.TotalGames, first.Avatar, first.Ban));

        await Store.RecordResultAsync("carol", GameOutcome.Win, 20);
        await Store.RecordResultAsync("carol", GameOutcome.Win, 20);
        Assert.Equal(new PoolStats(1240, 2, 0, 0, 0, 2), await Store.LoadStatsAsync("carol"));
        await Store.RecordResultAsync("carol", GameOutcome.Loss, -15);
        Assert.Equal(new PoolStats(1225, 2, 1, 0, 0, -1), await Store.LoadStatsAsync("carol"));
        await Store.RecordResultAsync("carol", GameOutcome.Draw, 0);
        Assert.Equal(new PoolStats(1225, 2, 1, 1, 0, 0), await Store.LoadStatsAsync("carol"));
        Assert.Equal(3, (await Store.LoadPlayerAsync("carol", "10.9.9.9"))!.TotalGames); // wins + losses + aborted

        // dave's profile shares carol's IP once loaded; banning carol bans every record on that IP.
        await Store.LoadPlayerAsync("dave", "10.9.9.9");
        await Store.BanAsync("dave", BanType.Mute, database.Clock.GetUtcNow().UtcDateTime, 5, "spam", "auto", "10.9.9.9");
        await Store.BanAsync("carol", BanType.Ban, database.Clock.GetUtcNow().UtcDateTime, -1, "cheat", "admin", null);
        Assert.Equal(BanType.Ban, (await Store.LoadPlayerAsync("dave", "10.9.9.9"))!.Ban!.Type);

        // A shorter one, as an admin can order it for carol; and once it is over, it is forgotten, but not dave's.
        await Store.BanAsync("carol", BanType.Ban, database.Clock.GetUtcNow().UtcDateTime, 5, "enough", "admin", null, isOrder: true);
        await Store.DeleteEndedBansAsync("carol", "10.9.9.9", database.Clock.GetUtcNow().UtcDateTime.AddMinutes(4));
        Assert.Equal(5, (await Store.LoadPlayerAsync("carol", "10.9.9.9"))!.Ban!.Minutes);
        await Store.DeleteEndedBansAsync("carol", "10.9.9.9", database.Clock.GetUtcNow().UtcDateTime.AddMinutes(5));
        Assert.Null((await Store.LoadPlayerAsync("carol", "10.9.9.9"))!.Ban);
        Assert.Equal(BanSnapshot.ForGood, (await Store.LoadPlayerAsync("dave", "10.9.9.9"))!.Ban!.Minutes);

        Assert.True(await Store.SetPreferenceAsync("carol", "pool_cue_max", "12"));
        Assert.False(await Store.SetPreferenceAsync("carol", "pool_cue_max", "lots"));
        Assert.False(await Store.SetPreferenceAsync("carol", "password_hash", "x"));
        var prefs = await Store.LoadPreferencesAsync("carol", AccountPreferences.PoolRoomKeys);
        Assert.Equal(AccountPreferences.PoolRoomKeys, prefs.Select(preference => preference.Key));
        Assert.Contains(KeyValuePair.Create("pool_cue_max", "12"), prefs);
        Assert.Contains(KeyValuePair.Create("pool_table_color", "Classic"), prefs);

        await Store.SetAvatarAsync("carol", 7);
        await Store.SetMoreFlagsAsync("carol", 1);
        await Store.SetFlagsAsync("carol", 4);
        var after = (await Store.LoadPlayerAsync("carol", "10.9.9.9"))!;
        Assert.Equal(((byte)7, 1, 4L), (after.Avatar, after.MoreFlags, after.Flags));

        await Store.SetRoomOccupancyAsync("beginner_lounge", 2);
        var id = await Store.InsertGameAsync(new PoolGameRecord { PlayedAt = database.Clock.GetUtcNow().UtcDateTime, Flags = 1, Result = [0, 0, 0, 1] });
        Assert.True(id > 0);
        await using var context = await database.Factory.CreateDbContextAsync();
        Assert.Equal(2, (await context.PoolRooms.SingleAsync(room => room.Name == "beginner_lounge")).OccupantCount);
    }

    [SkippableFact]
    public async Task NamesCompareExactlyOnEveryProvider()
    {
        RequireDatabase();
        // SQL Server's default collations ignore case; the columns use a binary one so names behave as on PostgreSQL.
        Assert.Equal(AccountResult.Ok, (await Accounts.RegisterAsync("erin", "cue-tip-0", "10.2.2.2")).Result);
        // Nobody can take a name that looks like it, but there may be some from before that rule.
        Assert.Equal(AccountResult.NameTaken, (await Accounts.RegisterAsync("Erin", "cue-tip-2", "10.2.2.2")).Result);

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            context.Accounts.Add(new Account { Name = "Erin", PasswordHash = AccountService.HashPassword("cue-tip-2"), Status = AccountStatus.Active });
            await context.SaveChangesAsync();
        }

        Assert.Equal(AccountResult.UnknownUser, (await Accounts.LoginAsync("ERIN", "cue-tip-0", "10.2.2.2")).Result);
        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("Erin", "cue-tip-0", "10.2.2.2")).Result);
        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("erin", "cue-tip-0", "10.2.2.2")).Result);
        Assert.False(await Store.AccountExistsAsync("eRin"));
    }

    /// <summary>A short ban or mute mustn't put an end to a longer one: not the player's own, nor that of others at their address.</summary>
    [SkippableFact]
    public async Task TheBanOrMuteThatLastsLongerStays()
    {
        RequireDatabase();
        var now = database.Clock.GetUtcNow().UtcDateTime;

        foreach (var name in new[] { "gina", "hugo", "iris" })
        {
            await Accounts.RegisterAsync(name, "cue-tip-0", "10.4.4.4");
            await Store.LoadPlayerAsync(name, "10.4.4.4");
        }

        await Store.BanAsync("gina", BanType.Ban, now, -1, "cheat", "admin", "10.4.4.4");
        await Store.BanAsync("iris", BanType.Mute, now, 2, "noise", "auto", "10.4.4.4");
        await Store.BanAsync("hugo", BanType.Mute, now, 5, "chat flood", "auto", "10.4.4.4");
        Assert.Equal((BanType.Ban, -1L, "cheat"), await BanOf("gina"));
        Assert.Equal((BanType.Mute, 5L, "chat flood"), await BanOf("hugo"));
        Assert.Equal((BanType.Mute, 5L, "chat flood"), await BanOf("iris"));

        // Nor does one that comes later but ends sooner, of either kind.
        await Store.BanAsync("hugo", BanType.Mute, now, -1, "for good", "admin", "10.4.4.4");
        await Store.BanAsync("hugo", BanType.Ban, now.AddMinutes(1), 5, "ping flood", "auto", "10.4.4.4");
        Assert.Equal((BanType.Mute, -1L, "for good"), await BanOf("hugo"));
        Assert.Equal((BanType.Ban, -1L, "cheat"), await BanOf("gina"));
    }

    /// <summary>Whoever is banned or muted takes others at their address with them, but only those who are banned or muted themselves.</summary>
    [SkippableFact]
    public async Task ABanSpreadsToThoseWhoAreStillBannedOrMuted()
    {
        RequireDatabase();
        var now = database.Clock.GetUtcNow().UtcDateTime;

        foreach (var name in new[] { "wim", "xia", "yan", "zoe" })
        {
            await Accounts.RegisterAsync(name, "cue-tip-0", "10.4.4.5");
        }

        // Zoe's is long over; the row is only still there because Zoe hasn't been back.
        await Store.BanAsync("zoe", BanType.Mute, now.AddDays(-90), 5, "chat flood", "auto", "10.4.4.5");
        await Store.BanAsync("xia", BanType.Ban, now, 5, "ping flood", "auto", "10.4.4.5");
        await Store.BanAsync("wim", BanType.Mute, now.AddSeconds(5), 5, "chat flood", "auto", "10.4.4.5");
        Assert.Equal((BanType.Ban, 5L, "ping flood"), await BanOf("xia"));

        await Store.BanAsync("yan", BanType.Ban, now.AddSeconds(10), -1, "cheat", "admin", "10.4.4.5");
        Assert.Equal((BanType.Ban, -1L, "cheat"), await BanOf("xia"));
        Assert.Equal((BanType.Ban, -1L, "cheat"), await BanOf("wim"));
        Assert.Equal((BanType.Mute, 5L, "chat flood"), await BanOf("zoe"));
    }

    private async Task<(BanType Type, long Minutes, string Reason)?> BanOf(string name) =>
        (await Store.LoadPlayerAsync(name, "10.4.4.4"))!.Ban is { } ban ? (ban.Type, ban.Minutes, ban.Reason) : null;

    [SkippableFact]
    public async Task TimestampsReadBackAsUtc()
    {
        RequireDatabase();
        DateTime banDate = new(2026, 10, 25, 13, 14, 15, DateTimeKind.Utc);
        await Accounts.RegisterAsync("frank", "cue-tip-0", "10.3.3.3");
        await Store.BanAsync("frank", BanType.Mute, banDate, 10, "noise", "admin", "10.3.3.3");
        var ban = (await Store.LoadPlayerAsync("frank", "10.3.3.3"))!.Ban!;
        Assert.Equal(banDate, ban.Date);
        Assert.Equal(DateTimeKind.Utc, ban.Date.Kind);

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            var signIn = await context.SignIns.AsNoTracking().SingleAsync(candidate => candidate.Name == "frank");
            Assert.Equal(DateTimeKind.Utc, signIn.ExpiresAt.Kind);
            Assert.Equal(database.Clock.GetUtcNow().UtcDateTime + AccountService.SessionLifetime, signIn.ExpiresAt);
        }

        // Without a time, the database's own "now" default (UTC on every provider) fills it in.
        var id = await Store.InsertGameAsync(new PoolGameRecord { Flags = 2 });

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            var game = await context.PoolGames.AsNoTracking().SingleAsync(storedGame => storedGame.Id == id);
            Assert.Equal(DateTimeKind.Utc, game.PlayedAt.Kind);
            Assert.InRange(game.PlayedAt, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(5));
        }
    }

    [SkippableFact]
    public async Task GameIdsIncrease()
    {
        RequireDatabase();
        var first = await Store.InsertGameAsync(new PoolGameRecord { PlayedAt = database.Clock.GetUtcNow().UtcDateTime, Flags = 1 });
        var second = await Store.InsertGameAsync(new PoolGameRecord { PlayedAt = database.Clock.GetUtcNow().UtcDateTime, Flags = 1 });
        Assert.True(second > first);
    }
}
