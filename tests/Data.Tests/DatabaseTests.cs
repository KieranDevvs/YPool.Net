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
        var (result, ticket) = await Accounts.RegisterAsync("alice", "pw1", "10.0.0.1");
        Assert.Equal(AccountResult.Ok, result);
        Assert.Equal(32, ticket!.SessionToken.Length);
        Assert.Equal(AccountResult.NameTaken, (await Accounts.RegisterAsync("alice", "x", "10.0.0.1")).Result);
        Assert.Equal(AccountResult.InvalidName, (await Accounts.RegisterAsync("bad name!", "x", "10.0.0.1")).Result);
        Assert.Equal(AccountResult.InvalidName, (await Accounts.RegisterAsync(new string('a', 33), "x", "10.0.0.1")).Result);
        Assert.Equal(AccountResult.InvalidPassword, (await Accounts.RegisterAsync("bob", "", "10.0.0.1")).Result);

        Assert.True(await Accounts.IsValidSessionAsync("alice", ticket.SessionToken));
        Assert.False(await Accounts.IsValidSessionAsync("alice", "nope"));

        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("alice", "wrong", "10.0.0.2")).Result);
        Assert.Equal(AccountResult.UnknownUser, (await Accounts.LoginAsync("nobody", "pw1", "10.0.0.2")).Result);
        var (loginResult, login) = await Accounts.LoginAsync(" alice ", "pw1", "10.0.0.2");
        Assert.Equal(AccountResult.Ok, loginResult);
        Assert.False(await Accounts.IsValidSessionAsync("alice", ticket.SessionToken)); // replaced
        Assert.True(await Accounts.IsValidSessionAsync("alice", login!.SessionToken));

        database.Clock.Advance(TimeSpan.FromHours(25));
        Assert.False(await Accounts.IsValidSessionAsync("alice", login.SessionToken)); // expired

        var (changed, newTicket) = await Accounts.ChangePasswordAsync("alice", "pw1", "pw2", "10.0.0.3");
        Assert.Equal(AccountResult.Ok, changed);
        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("alice", "pw1", "10.0.0.3")).Result);
        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("alice", "pw2", "10.0.0.3")).Result);
        Assert.Equal(AccountResult.Ok, await Accounts.LogoutAsync("alice", (await Accounts.LoginAsync("alice", "pw2", "1.1.1.1")).Ticket!.SessionToken));
        _ = newTicket;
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
            Assert.StartsWith("pbkdf2$120000$", stored);
            Assert.True(AccountService.VerifyPassword("plain", stored));
        }

        Assert.Equal(AccountResult.ConfirmationPending, (await Accounts.LoginAsync("pending", "s3cret!", "1.2.3.4")).Result);
        Assert.Equal(AccountResult.Disabled, (await Accounts.LoginAsync("disabled", "s3cret!", "1.2.3.4")).Result);
    }

    [SkippableFact]
    public async Task PoolProfilesResultsBansAndPreferences()
    {
        RequireDatabase();
        await Accounts.RegisterAsync("carol", "pw", "10.1.1.1");
        await Accounts.RegisterAsync("dave", "pw", "10.1.1.1");
        Assert.Null(await Store.LoadPlayerAsync("nobody", "1.1.1.1"));

        var first = (await Store.LoadPlayerAsync("carol", "10.9.9.9"))!;
        Assert.Equal((1200, 0, (byte)1, null as BanSnapshot), (first.Rating, first.TotalGames, first.Avatar, first.Ban));

        await Store.RecordResultAsync("carol", GameOutcome.Win, 1220);
        await Store.RecordResultAsync("carol", GameOutcome.Win, 1240);
        Assert.Equal(new PoolStats(1240, 2, 0, 0, 0, 2), await Store.LoadStatsAsync("carol"));
        await Store.RecordResultAsync("carol", GameOutcome.Loss, 1225);
        Assert.Equal(new PoolStats(1225, 2, 1, 0, 0, -1), await Store.LoadStatsAsync("carol"));
        await Store.RecordResultAsync("carol", GameOutcome.Draw, 1225);
        Assert.Equal(new PoolStats(1225, 2, 1, 1, 0, 0), await Store.LoadStatsAsync("carol"));
        Assert.Equal(3, (await Store.LoadPlayerAsync("carol", "10.9.9.9"))!.TotalGames); // wins + losses + aborted

        // dave's profile shares carol's IP once loaded; banning carol bans every record on that IP.
        await Store.LoadPlayerAsync("dave", "10.9.9.9");
        await Store.BanAsync("dave", BanType.Mute, database.Clock.GetUtcNow().UtcDateTime, 5, "spam", "auto", "10.9.9.9");
        await Store.BanAsync("carol", BanType.Ban, database.Clock.GetUtcNow().UtcDateTime, -1, "cheat", "admin", null);
        Assert.Equal(BanType.Ban, (await Store.LoadPlayerAsync("dave", "10.9.9.9"))!.Ban!.Type);
        await Store.DeleteBanAsync("carol", "10.9.9.9");
        Assert.Null((await Store.LoadPlayerAsync("dave", "10.9.9.9"))!.Ban);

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
        Assert.Equal(AccountResult.Ok, (await Accounts.RegisterAsync("erin", "pw", "10.2.2.2")).Result);
        Assert.Equal(AccountResult.Ok, (await Accounts.RegisterAsync("Erin", "pw2", "10.2.2.2")).Result);
        Assert.Equal(AccountResult.UnknownUser, (await Accounts.LoginAsync("ERIN", "pw", "10.2.2.2")).Result);
        Assert.Equal(AccountResult.WrongPassword, (await Accounts.LoginAsync("Erin", "pw", "10.2.2.2")).Result);
        Assert.Equal(AccountResult.Ok, (await Accounts.LoginAsync("erin", "pw", "10.2.2.2")).Result);
        Assert.False(await Store.AccountExistsAsync("eRin"));
    }

    [SkippableFact]
    public async Task TimestampsReadBackAsUtc()
    {
        RequireDatabase();
        DateTime banDate = new(2026, 10, 25, 13, 14, 15, DateTimeKind.Utc);
        await Accounts.RegisterAsync("frank", "pw", "10.3.3.3");
        await Store.BanAsync("frank", BanType.Mute, banDate, 10, "noise", "admin", "10.3.3.3");
        var ban = (await Store.LoadPlayerAsync("frank", "10.3.3.3"))!.Ban!;
        Assert.Equal(banDate, ban.Date);
        Assert.Equal(DateTimeKind.Utc, ban.Date.Kind);

        await using (var context = await database.Factory.CreateDbContextAsync())
        {
            var account = await context.Accounts.AsNoTracking().SingleAsync(candidate => candidate.Name == "frank");
            Assert.Equal(DateTimeKind.Utc, account.SessionExpiresAt.Kind);
            Assert.Equal(database.Clock.GetUtcNow().UtcDateTime + AccountService.SessionLifetime, account.SessionExpiresAt);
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
