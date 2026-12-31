using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Server.Tests;
using RoomState = YPool.Client.Core.Room.RoomState;

namespace YPool.Client.Core.Tests.Scenarios;

/// <summary>
/// Scripted sessions of several players on the real server, recorded as <see cref="EventTranscript"/>s and compared
/// with the transcripts in <c>baselines/protocol/transcripts</c>: any difference in what a player could see or hear (an
/// event, its order, its timing, its text, the table state) fails here, whatever the bytes on the wire.
/// <para>Set <c>YPOOL_UPDATE_TRANSCRIPTS=1</c> to rewrite them (only when a change in behaviour is intended).</para>
/// </summary>
public class ProtocolScenarioTests
{
    private readonly InProcessServer _server = new();
    private readonly EventTranscript _transcript;
    private readonly Dictionary<string, InProcessServer.Connection> _players = new(StringComparer.Ordinal);

    public ProtocolScenarioTests()
    {
        _transcript = new EventTranscript(() => _server.NowMilliseconds);
    }

    private InProcessServer.Connection Join(string name, string? token = null, bool wait = true, string room = "beginner_lounge")
    {
        // A second connection with the same name is recorded (and kept) under its own label.
        var label = name;

        for (var copy = 2; _players.ContainsKey(label); copy++)
        {
            label = $"{name}#{copy}";
        }

        _transcript.Note($"{label} connects to {room}");
        // A client is attached before its first message arrives, so the login and the room's arrival burst are recorded.
        var options = new ClientOptions();
        InProcessServer.Connection? connection = null;
        connection = _server.Connect(name, room, options, token, wait: false, attach: client => _transcript.Attach(label, client));

        if (wait)
        {
            _server.RunUntil(() => connection.Room.State == RoomState.InRoom, 2_000);
        }

        _players[label] = connection;

        return connection;
    }

    private RoomClient Room(string name) => _players[name].Room;

    private PoolTableClient Table(string name, int number) => Room(name).Tables[number]?.Client ?? throw new InvalidOperationException($"{name} is not at table {number}");

    private void Run(long milliseconds = 300) => _server.RunFor(milliseconds);

    private void Step(string what, Action action, long milliseconds = 300)
    {
        _transcript.Note(what);
        action();
        Run(milliseconds);
    }

    private void Verify(string name)
    {
        _transcript.Note("final state");

        foreach (var (player, connection) in _players.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            _transcript.Line(StateDump.Room(player, connection.Room));
        }

        _transcript.Line(StateDump.Database(_server.Database));
        Transcripts.Check(name, _transcript.ToString());
    }

    private int CreateTable(string host, TableOptions options)
    {
        var before = Enumerable.Range(1, 255).Where(number => Room(host).Tables[number]?.Client is not null).ToHashSet();
        Room(host).CreateTable(options);
        _server.RunUntil(() => Enumerable.Range(1, 255).Any(number => Room(host).Tables[number]?.Client is not null && !before.Contains(number)), 2_000);

        return Enumerable.Range(1, 255).First(number => Room(host).Tables[number]?.Client is not null && !before.Contains(number));
    }

    /// <summary>Two players seated and started at a new table.</summary>
    private int StartGame(string first, string second, TableOptions options)
    {
        var number = CreateTable(first, options);
        Step($"{first} sits", () => Table(first, number).Sit(0));
        Step($"{second} joins and sits", () => Room(second).JoinAndSit(number, 1));
        _server.RunUntil(() => Table(first, number).IsReadyToStart && Table(second, number).IsReadyToStart, 10_000);
        Step("both start", () =>
        {
            Table(first, number).StartGame();
            Table(second, number).StartGame();
        });
        _server.RunUntil(() => Table(first, number).IsRunning && Table(second, number).IsRunning, 5_000);

        return number;
    }

    private (string Name, PoolTableClient Table) Shooter(int number, params string[] seated)
    {
        foreach (var name in seated)
        {
            var table = Table(name, number);

            if (table.IsMyTurn)
            {
                return (name, table);
            }
        }

        throw new InvalidOperationException("nobody's turn");
    }

    /// <summary>A shot of the cue ball at the first ball on the table, aimed through the cue updates first.</summary>
    private void Shoot(int number, string[] seated, int power, int englishX = 0, int englishY = 0, int ballOffset = 0)
    {
        var (name, table) = Shooter(number, seated);
        var targets = table.Pool.Balls.Where(ball => ball.Index != PoolRules.CueBall && !ball.InSlot).ToList();
        var target = targets[ballOffset % targets.Count];
        var tip = TestStrike.At(table.Pool, power, target.Index);
        var turn = table.State.Turn;

        Step($"{name} aims", () => table.SetCue(table.Cue with { Pull = (power - 10) << 16, Mark = new Vec(2 * englishX, 2 * englishY) }), 1_200);
        Step($"{name} shoots", () => Assert.True(table.Strike(PoolRules.CueBall, tip, TestStrike.Spin(englishX, englishY))), 0);
        _server.RunUntil(() => seated.All(player => !Table(player, number).IsRunning || Table(player, number).State.Turn > turn), 90_000);
        Run(200);
    }

    /// <summary>Asks for something that the screen doesn't offer, as a changed client could.</summary>
    private void Force(string name, int number, TableCommandKind kind, int choice)
    {
        var state = Table(name, number).State;
        Room(name).Send(new ClientMessage.Ask(number, kind, state.Opening, state.GameNumber, state.Turn, "", choice, false));
    }

    [Fact]
    public void RoomLife()
    {
        _server.Database.Add("zed", account =>
        {
            account.Token = "tok-zed";
            account.Avatar = 7;
            account.Rating = 1650;
            account.Wins = 30;
            account.MoreFlags = 3;
        });
        Join("alice");
        Join("bob");
        Join("zed");

        Step("room chat, plain and awkward", () =>
        {
            Room("alice").SendChat("hello room");
            Room("bob").SendChat("");
            Room("zed").SendChat("café 中文 🎱 tab\tnul\0end");
            Room("alice").SendChat("lone \ud800 high and \udc00 low");
            Room("bob").SendChat(new string('x', 3_000));
            Room("zed").SendChat(new string('é', 1_500));
        });
        Step("private messages", () =>
        {
            Room("alice").SendPrivateMessage("bob", "psst 😀");
            Room("bob").SendPrivateMessage("nobody", "lost");
            Room("zed").SendPrivateMessage("alice", "");
        });
        Step("ping and information", () =>
        {
            Room("alice").Ping("bob");
            Room("alice").Ping("nobody");
            Room("bob").RequestInformation("zed");
            Room("bob").RequestInformation("nobody");
        });
        Step("avatars", () =>
        {
            Room("alice").ChangeAvatar(12);
            Room("bob").ChangeAvatar(0);
        });
        Step("preferences", () =>
        {
            Room("alice").SetPreference("games_common_sound", true);
            Room("alice").SetPreference("po_table_color", "0x00ff00");
            Room("bob").SetPreference("unknown_key", "ümläut");
        });
        Step("ignoring", () =>
        {
            Assert.True(Room("alice").Ignore("bob"));
            Assert.False(Room("alice").Ignore("alice"));
        });
        Step("ignored chat and messages", () =>
        {
            Room("bob").SendChat("can alice hear me");
            Room("bob").SendPrivateMessage("alice", "hello?");
        });
        Step("unignoring", () => Room("alice").Unignore("bob"));
        Step("friends only and declining invitations", () =>
        {
            Room("zed").SetInstantMessagesFromFriendsOnly(true);
            Room("bob").SetDeclineAllInvitations(true);
            Room("alice").SendPrivateMessage("zed", "are we friends");
        });
        Step("statuses and error reports", () =>
        {
            Room("bob").ReportError("something broke é");
        });
        Step("a late arrival sees everyone", () => Join("carol"));
        Step("bob leaves", () => Room("bob").Exit(), 500);
        Step("alice logs in again elsewhere", () => Join("alice"), 500);
        Verify("room_life");
    }

    [Fact]
    public void Logins()
    {
        _server.Database.Add("banned", account =>
        {
            account.Token = "tok-banned";
            account.Ban = new YPool.Data.BanSnapshot(YPool.Data.BanType.Ban, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), -1, "cheating");
        });
        _server.Database.Add("muted", account =>
        {
            account.Token = "tok-muted";
            account.Ban = new YPool.Data.BanSnapshot(YPool.Data.BanType.Mute, new DateTime(2026, 10, 25, 11, 0, 0, DateTimeKind.Utc), 600, "spam");
        });
        Join("alice");
        Step("a wrong token", () => Join("alice", token: "wrong", wait: false), 500);
        Step("an unknown account", () => Join("ghost", token: "x", wait: false), 500);
        Step("a banned player", () => Join("banned", wait: false), 500);
        Step("a muted player", () => Join("muted"), 500);
        Step("the muted player chats", () =>
        {
            Room("muted").SendChat("can anyone hear");
            Room("muted").SendPrivateMessage("alice", "hi");
        });
        Verify("logins");
    }

    [Fact]
    public void Moderation()
    {
        _server.Database.Add("admin", account =>
        {
            account.Token = "tok-admin";
            account.Flags = 4;
        });
        Join("admin");
        Join("alice");
        Join("bob");
        Join("carol");
        Step("a non-admin tries to ban", () => Room("alice").Ban("bob", 10, "no"));
        Step("the admin mutes bob", () => Room("admin").Mute("bob", 5, "language"));
        Step("bob tries to talk", () => Room("bob").SendChat("hello?"));
        Step("the admin bans carol", () => Room("admin").Ban("carol", 1, "rude"), 500);
        Step("the admin bans someone who is away", () => Room("admin").Ban("dave", -1, "away"));
        Step("alice floods the chat", () =>
        {
            for (var i = 0; i < 62; i++)
            {
                Room("alice").SendChat($"spam {i}");
            }
        }, 500);
        Step("alice keeps going", () => Room("alice").SendChat("still here"));
        Verify("moderation");
    }

    [Fact]
    public void Tables()
    {
        Join("alice");
        Join("bob");
        Join("carol");
        var first = 0;
        var second = 0;
        var third = 0;
        Step("alice creates a described, timed table", () => first = CreateTable("alice", new TableOptions
        {
            TimerSeconds = 45,
            AllowForceForfeit = false,
            Description = "  friendly é game  ",
        }));
        Step("bob creates a training table", () => second = CreateTable("bob", new TableOptions { Training = true, NineBall = true }));
        Step("carol creates a 9-ball table", () => third = CreateTable("carol", new TableOptions { NineBall = true, Rated = false, TimerSeconds = 20 }));
        Step("a table the game doesn't offer", () => Room("alice").CreateTable(new TableOptions { TimerSeconds = 3 }));
        Step("bob watches alice's table and sits", () =>
        {
            Room("bob").JoinTable(first);
            Room("bob").Sit(first, 1);
        });
        Step("alice sits, then stands", () =>
        {
            Table("alice", first).Sit(0);
        });
        Step("alice stands", () => Table("alice", first).Stand());
        Step("table chat and focus", () =>
        {
            Table("alice", first).SendChat("welcome 🎱");
            Table("bob", first).SendChat("thanks");
            Table("bob", first).SetFocus(false);
            Table("bob", first).SetFocus(true);
        });
        Step("privacy", () =>
        {
            Table("alice", first).SetPrivacy(TablePrivacy.Protected);
            Table("bob", first).SetPrivacy(TablePrivacy.Private);
        });
        Step("carol can't sit at a protected table", () =>
        {
            Room("carol").JoinTable(first);
            Room("carol").Sit(first, 0);
        });
        Step("alice makes it private", () => Table("alice", first).SetPrivacy(TablePrivacy.Private));
        Step("a late arrival sees the tables", () => Join("dave"));
        Step("dave can't join a private table", () => Room("dave").JoinTable(first));
        Step("alice invites dave", () => Table("alice", first).Invite("dave"));
        Step("dave declines", () => Room("dave").DeclineInvitation(first, "busy é"));
        Step("alice invites dave again and he joins", () =>
        {
            Table("alice", first).Invite("dave");
        });
        Step("dave joins", () => Room("dave").AcceptInvitation(first));
        Step("invitations nobody wants", () =>
        {
            Table("alice", first).Invite("nobody");
            Table("bob", first).Invite("dave");
        });
        Step("alice boots carol", () => Table("alice", first).Boot("carol"));
        Step("carol tries to come back", () => Room("carol").JoinTable(first));
        Step("a watcher tries to boot", () => Table("dave", first).Boot("bob"));
        Step("carol watches bob", () => Room("carol").Watch("bob"));
        Step("watching someone who isn't at a table, or here", () =>
        {
            Room("carol").Watch("carol");
            Room("carol").Watch("nobody");
        });
        Step("dave plays now", () => Room("dave").PlayNow());
        Step("alice leaves her table: the host moves on", () => Room("alice").LeaveTable(first));
        Step("everyone leaves the training table", () => Room("bob").LeaveTable(second));
        Step("tables that aren't there", () =>
        {
            Room("alice").JoinTable(200);
            Room("alice").LeaveTable(201);
            Room("alice").Sit(202, 0);
        });
        Step("avatar change while seated", () => Room("bob").ChangeAvatar(20), 300);
        Step("bob leaves the room while seated", () => Room("bob").Exit(), 500);
        Step("the last watchers leave the training table", () =>
        {
            Room("carol").LeaveTable(second);
            Room("dave").LeaveTable(second);
            Room("alice").LeaveTable(second);
        }, 500);
        _ = third;
        Verify("tables");
    }

    [Fact]
    public void RatedEightBall()
    {
        Join("alice");
        Join("bob");
        var number = StartGame("alice", "bob", new TableOptions { Rated = true });
        string[] seated = ["alice", "bob"];
        var (breaker, breakTable) = Shooter(number, seated);
        var cueBall = breakTable.Pool.Balls[0];
        Step($"{breaker} moves the cue ball for the break", () => breakTable.PlaceBall(0, cueBall.X.Raw - (15 << 16), cueBall.Y.Raw + (20 << 16)));
        Step($"{breaker} moves it again, off the table", () => breakTable.PlaceBall(0, -(3 << 16), 900 << 16));
        Shoot(number, seated, 110);
        Step("a group choice and a called pocket out of turn", () =>
        {
            // The client only offers them when the rules ask: the server refuses them all.
            var (shooter, _) = Shooter(number, seated);
            Force(shooter, number, TableCommandKind.ChooseGroup, (int)BallGroup.Stripes);
            Force(shooter, number, TableCommandKind.CallPocket, 4);
            var other = seated.First(player => player != shooter);
            Force(other, number, TableCommandKind.ChooseGroup, (int)BallGroup.Solids);
            Force(other, number, TableCommandKind.CallPocket, 2);
        });
        Step("a late watcher arrives mid-game", () =>
        {
            Join("carol");
            Room("carol").JoinTable(number);
        }, 500);

        for (var shot = 0; shot < 6; shot++)
        {
            var (shooter, table) = Shooter(number, seated);

            if (table.Pool.Phase == RulesPhase.ChoosingGroup)
            {
                Step($"{shooter} picks solids", () => table.ChooseMyGroup(BallGroup.Solids));
            }

            if (table.Pool.BallInHand)
            {
                var white = table.Pool.Balls[0];
                Step($"{shooter} moves the cue ball", () => table.PlaceBall(0, white.X.Raw - (5 << 16), white.Y.Raw + (3 << 16)));
            }

            Shoot(number, seated, 40 + shot * 13, englishX: shot % 3 - 1, englishY: shot % 2, ballOffset: shot);
        }

        Step("carol chats at the table", () => Table("carol", number).SendChat("nice shot"));
        Step("bob asks to cancel", () => Table("bob", number).RequestCancel(false));
        Step("alice refuses", () => Table("alice", number).AnswerCancel(false));
        Step("alice resigns", () => Table("alice", number).Resign(), 1_000);
        Step("both start a second game", () =>
        {
            Table("alice", number).StartGame();
            Table("bob", number).StartGame();
        }, 1_000);
        Step("bob asks to save and cancel", () => Table("bob", number).RequestCancel(true));
        Step("alice accepts", () => Table("alice", number).AnswerCancel(true), 1_000);
        Verify("rated_eight_ball");
    }

    [Fact]
    public void NineBallAndTraining()
    {
        Join("alice");
        Join("bob");
        var number = StartGame("alice", "bob", new TableOptions { NineBall = true, Rated = false, TimerSeconds = 20 });
        string[] seated = ["alice", "bob"];
        Shoot(number, seated, 115);
        Step("the shooter lets the clock run out", () => { }, 25_000);
        var (_, current) = Shooter(number, seated);
        Shoot(number, seated, 70, ballOffset: 2);
        _ = current;
        Step("bob stands mid-game", () => Table("bob", number).Stand(), 500);

        var training = CreateTable("alice", new TableOptions { Training = true });
        Step("alice sits at a training table", () => Table("alice", training).Sit(0));
        _server.RunUntil(() => Table("alice", training).IsReadyToStart, 10_000);
        Step("alice starts it", () => Table("alice", training).StartGame(), 500);
        Shoot(training, ["alice"], 90);
        Step("alice resets the rack", () => Table("alice", training).Reset(), 500);
        Shoot(training, ["alice"], 60, englishY: -1, ballOffset: 4);
        Step("alice calls a pocket", () => Table("alice", training).CallPocket(3));
        Verify("nine_ball_and_training");
    }

    [Fact]
    public void EightBallToTheEnd()
    {
        Join("alice");
        Join("bob");
        var number = StartGame("alice", "bob", new TableOptions { Rated = true, TimerSeconds = 30 });
        string[] seated = ["alice", "bob"];

        for (var shot = 0; shot < 300 && Table("alice", number).IsRunning; shot++)
        {
            var (shooter, table) = Shooter(number, seated);

            if (table.Pool.Phase == RulesPhase.ChoosingGroup)
            {
                Step($"{shooter} picks stripes", () => table.ChooseMyGroup(BallGroup.Stripes));
            }

            if (PoolRules.CallsPocket(table.Pool.Rules))
            {
                Step($"{shooter} calls a pocket", () => table.CallPocket(shot % 6));
            }

            Shoot(number, seated, 30 + shot * 37 % 90, englishX: shot % 5 - 2, ballOffset: shot * 3);
        }

        Verify("eight_ball_to_the_end");
    }

}

/// <summary>Plain-text dumps of client and database state for the transcripts.</summary>
file static class StateDump
{
    public static string Room(string who, RoomClient room)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{who}: state {room.State} me {EventTranscript.Format(room.MyName)} flags {room.Flags} friendsOnly {room.InstantMessagesFromFriendsOnly}\n");

        foreach (var player in room.Players.Values.OrderBy(player => player.Name, StringComparer.Ordinal))
        {
            text.Append(CultureInfo.InvariantCulture,
                $"  player {EventTranscript.Format(player.Name)} caption {EventTranscript.Format(player.Caption)} rating {player.Rating} avatar {player.Avatar} flags {player.PublicFlags} tables [{string.Join(",", player.Tables.Select(table => table.Number))}]\n");
        }

        text.Append(CultureInfo.InvariantCulture, $"  friends {EventTranscript.Format(room.Friends)} ignored {EventTranscript.Format(room.IgnoredNames.Order(StringComparer.Ordinal).ToList())}\n");
        text.Append(CultureInfo.InvariantCulture, $"  preferences {EventTranscript.Format(room.Preferences.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}").ToList())}\n");

        foreach (var table in room.Tables.Where(table => table is not null))
        {
            text.Append(CultureInfo.InvariantCulture,
                $"  table {table!.Number} {table.Settings.Kind} training {table.Settings.Training} rated {table.Settings.Rated} timer {table.Settings.Timer} forfeits {table.Settings.Forfeits} description {EventTranscript.Format(table.Description)} seats {EventTranscript.Format(table.Seats)} watchers {EventTranscript.Format(table.Watchers)} privacy {table.Privacy} invited {table.Invited}\n");

            if (table.Client is { } client)
            {
                text.Append(CultureInfo.InvariantCulture,
                    $"    client seat {client.MySeat} host {EventTranscript.Format(client.Host)} isHost {client.IsHost} seats {EventTranscript.Format(client.Seats)} avatars {EventTranscript.Format(client.SeatAvatars)} begin {EventTranscript.Format(client.SitBegin)} focused {EventTranscript.Format(client.Focused)} games {client.FinishedGameCount}\n");
                text.Append(CultureInfo.InvariantCulture,
                    $"    game {client.State.GameNumber} turn {client.State.Turn} cue {client.Cue} clock {client.ClockRunning}\n");
                text.Append(CultureInfo.InvariantCulture, $"    rules {client.Pool.Rules}\n");
                text.Append(CultureInfo.InvariantCulture, $"    balls {PlayedTable.Places(client)}\n");
            }
        }

        return text.ToString().TrimEnd('\n');
    }

    public static string Database(FakePersistence database)
    {
        var text = new StringBuilder("database:\n");

        foreach (var write in database.Writes)
        {
            text.Append("  ").Append(EventTranscript.Quote(write)).Append('\n');
        }

        foreach (var game in database.Games)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"  game flags {game.Flags} players {Convert.ToHexStringLower(game.Players ?? [])} old {Convert.ToHexStringLower(game.OldRatings ?? [])} new {Convert.ToHexStringLower(game.NewRatings ?? [])} result {Convert.ToHexStringLower(game.Result ?? [])}\n");
        }

        return text.ToString().TrimEnd('\n');
    }
}

/// <summary>Reads and writes the transcripts in <c>baselines/protocol/transcripts</c>.</summary>
file static class Transcripts
{
    public static void Check(string name, string actual)
    {
        var path = TestData.PathOf("protocol", "transcripts", $"{name}.txt");
        actual = actual.Replace("\r\n", "\n", StringComparison.Ordinal);

        if (Environment.GetEnvironmentVariable("YPOOL_UPDATE_TRANSCRIPTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual);

            return;
        }

        Assert.True(File.Exists(path), $"no transcript {path}: record it with YPOOL_UPDATE_TRANSCRIPTS=1");
        var expected = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);

        if (expected == actual)
        {
            return;
        }

        File.WriteAllText(Path.ChangeExtension(path, ".actual.txt"), actual);
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var line = 0;

        while (line < expectedLines.Length && line < actualLines.Length && expectedLines[line] == actualLines[line])
        {
            line++;
        }

        Assert.Fail($"{name} differs at line {line + 1}:\n  expected: {(line < expectedLines.Length ? expectedLines[line] : "(end)")}\n  actual:   {(line < actualLines.Length ? actualLines[line] : "(end)")}");
    }
}
