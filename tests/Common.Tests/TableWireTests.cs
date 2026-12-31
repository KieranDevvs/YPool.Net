using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Tests;

/// <summary>
/// What a player's screen reads of a table is what the rules say they may see of it: rooms are played at random, and after every
/// change each player's view, and the balls, go over the wire and back.
/// </summary>
public class TableWireTests
{
    private const long Hour = 3_600_000;
    private static readonly string[] Names = ["alice", "bob", "carol", "dave"];

    // The two ends number the players for themselves.
    private readonly PlayerNumbers _server = new();
    private readonly PlayerNumbers _screen = new();
    private int _inside;
    private int _outside;
    private int _shots;
    private int _middles;

    public TableWireTests()
    {
        foreach (var name in Names)
        {
            _server.Of(name);
        }

        foreach (var name in Names.Reverse())
        {
            _screen.Of(name);
        }
    }

    [Theory]
    [InlineData(1, GameKind.EightBall, false, true, 0)]
    [InlineData(2, GameKind.EightBall, false, false, 30)]
    [InlineData(3, GameKind.NineBall, false, true, 5)]
    [InlineData(4, GameKind.NineBall, false, false, 0)]
    [InlineData(5, GameKind.EightBall, true, false, 0)]
    [InlineData(6, GameKind.NineBall, true, false, 0)]
    public void EveryPlayersViewSurvivesTheTrip(int seed, GameKind kind, bool training, bool rated, int timer)
    {
        var random = new Random(seed);
        var settings = new TableSettings(kind, training, rated, timer, true);
        var room = RoomRules.OpenTable(RoomRules.Open(), settings, 1, 0);
        var balls = TablePlay.Opened(settings);
        var rail = default(RailState);
        var log = default(ContactLog);
        long now = 0;

        for (var step = 0; step < 3_000; step++)
        {
            if (!room.Tables.ContainsKey(1))
            {
                room = RoomRules.OpenTable(room, settings, random.Next(1, Names.Length + 1), now);
                balls = TablePlay.Opened(settings);
                rail = default;
            }

            var table = room.Tables[1];
            var before = balls;

            if (table.Game.Phase == RulesPhase.Moving && random.Next(4) != 0)
            {
                // Some of a shot, most of the time.
                for (var ticks = random.Next(1, 200); ticks > 0; ticks--)
                {
                    now += 15;
                    var logged = 0;
                    before = balls;
                    var goesOn = TablePlay.Tick(ref room, ref balls, 1, ref log, ref logged, now);
                    rail = Rail.Tick(Rail.Follow(rail, before.Balls, balls.Balls));

                    if (!goesOn)
                    {
                        break;
                    }
                }
            }
            else
            {
                now += random.Next(8) == 0 ? random.Next(20_000) : random.Next(200);
                var (command, aim) = Something(random, table, balls);
                var done = TablePlay.Do(room, balls, 1, command, aim, new TableFacts(false, false, true, random.Next(2)), Drawn(random), now);
                room = done.Room;
                balls = done.Balls;
                rail = Rail.Follow(command.Kind == TableCommandKind.Strike && done.Why == Refusal.None ? Rail.Strike(rail) : rail, before.Balls, balls.Balls);
                _shots += command.Kind == TableCommandKind.Strike && done.Why == Refusal.None ? 1 : 0;
            }

            if (room.Tables.TryGetValue(1, out var after))
            {
                for (var viewer = 1; viewer <= Names.Length; viewer++)
                {
                    CheckTable(after, viewer);
                }

                CheckBalls(after, balls, rail);
            }
        }

        Assert.True(_inside > 1_000 && _outside > 100 && _shots > 20 && _middles > 20, $"{_inside} inside, {_outside} outside, {_shots} shots, {_middles} in the middle of one");
    }

    private void CheckTable(TableState table, int viewer)
    {
        var seen = Screens.Seen(table, viewer);
        var writer = new WireWriter();
        TableWire.WriteTable(writer, seen, viewer, _server);
        var input = new WireReader(writer.ToArray());
        var read = TableWire.ReadTable(input, table.Settings, Renumbered(viewer), _screen, table.Now + Hour);
        Assert.Equal(0, input.Remaining);
        var isThere = table.There.Contains(viewer);
        _inside += isThere ? 1 : 0;
        _outside += isThere ? 0 : 1;

        // The same table, by this end's numbers and clock.
        Assert.Equal(seen.There.Select(Renumbered), read.There);
        Assert.True(read.Invited.SetEquals(seen.Invited.Select(Renumbered)));
        Assert.True(read.Barred.SetEquals(seen.Barred.Select(Renumbered)));
        Assert.True(read.Told.SetEquals(seen.Told.Select(Renumbered)));
        Assert.Empty(read.Unaware);
        Assert.Equal(seen.Invitations.Keys.Select(Renumbered), read.Invitations.Keys);
        Assert.Equal(seen.Invitations.Values.SelectMany(from => from).Select(Renumbered).Order(), read.Invitations.Values.SelectMany(from => from).Order());
        var expected = seen with
        {
            Now = seen.Now + Hour,
            Since = isThere ? seen.Since + Hour : read.Since,
            Host = Renumbered(seen.Host),
            Seat0 = Renumbered(seen.Seat0),
            Seat1 = Renumbered(seen.Seat1),
        };
        Assert.Equal(Plain(expected), Plain(read));
    }

    /// <summary>A table without what is compared by itself.</summary>
    private static TableState Plain(TableState table) => table with
    {
        There = [],
        Invited = ImmutableHashSet<int>.Empty,
        Barred = ImmutableHashSet<int>.Empty,
        Told = ImmutableHashSet<int>.Empty,
        Unaware = ImmutableHashSet<int>.Empty,
        Invitations = ImmutableDictionary<int, ImmutableHashSet<int>>.Empty,
    };

    private int Renumbered(int player) => _screen.Of(_server.NameOf(player));

    private Seat Renumbered(Seat seat) => seat with
    {
        Sitter = Renumbered(seat.Sitter),
        Owner = Renumbered(seat.Owner),
        Pressed = seat.Pressed < 0 ? -1 : seat.Pressed + Hour,
    };

    private void CheckBalls(TableState table, TableBalls balls, RailState rail)
    {
        var seen = TablePlay.Seen(table, balls);
        var isMoving = table.Game.Phase == RulesPhase.Moving;
        var writer = new WireWriter();
        TableWire.WriteBalls(writer, seen, rail, isMoving);
        var input = new WireReader(writer.ToArray());
        Assert.Equal(isMoving, TableWire.ReadBalls(input, table.Settings.Kind, out var read, out var readRail));
        Assert.Equal(0, input.Remaining);

        for (var ball = 0; ball < Table.Count; ball++)
        {
            Assert.Equal(seen.Balls[ball].Pocket, read.Balls[ball].Pocket);

            if (Table.IsInPlay(seen.Balls[ball]))
            {
                // A game that ends while they roll stops them where they are.
                Assert.Equal(isMoving ? seen.Balls[ball] : WholeShot.Resting(seen.Balls[ball].Place), read.Balls[ball]);
            }
        }

        Assert.Equal(rail.Out, readRail.Out);
        Assert.Equal(rail.Waiting, readRail.Waiting);
        Assert.Equal(rail.Ticks, readRail.Ticks);

        for (var number = 0; number < rail.Out; number++)
        {
            Assert.Equal(rail.Line[number], readRail.Line[number]);
        }

        for (var number = 0; number < rail.Waiting; number++)
        {
            Assert.Equal(rail.Queue[number], readRail.Queue[number]);
        }

        if (isMoving)
        {
            Assert.Equal(seen.Stroke, read.Stroke);
            _middles += seen.Stroke.Tick > 0 ? 1 : 0;
        }

        if (!TableRules.IsConfirmed(table))
        {
            Assert.Equal(0, read.Deal.Power);

            return;
        }

        Assert.Equal(seen.Deal.Power, read.Deal.Power);

        for (var ball = 0; ball < Table.Count; ball++)
        {
            Assert.Equal(seen.Racked[ball], read.Racked[ball]);
        }

        // What the rest of the shot comes to is the same too.
        if (isMoving && _middles % 25 == 0)
        {
            var log = default(ContactLog);
            var ours = seen;
            var theirs = read;
            bool goesOn;

            do
            {
                var logged = 0;
                goesOn = TablePlay.Roll(ref ours, ref log, ref logged);
                Assert.Equal(goesOn, TablePlay.Roll(ref theirs, ref log, ref logged));
            }
            while (goesOn);

            for (var ball = 0; ball < Table.Count; ball++)
            {
                Assert.Equal(ours.Balls[ball].Pocket, theirs.Balls[ball].Pocket);
                Assert.True(!Table.IsInPlay(ours.Balls[ball]) || ours.Balls[ball] == theirs.Balls[ball]);
            }

            Assert.Equal(TablePlay.ShotOf(ours), TablePlay.ShotOf(theirs));
        }
    }

    /// <summary>Something for somebody to do: more often than not the next thing the game waits for.</summary>
    private static (TableCommand Command, Aim Aim) Something(Random random, TableState table, TableBalls balls)
    {
        TableCommand By(TableCommandKind kind, int player, int other = 0, int choice = 0) =>
            new(kind, player, table.Opening, table.GameNumber, table.Turn, other, choice, random.Next(4) == 0);

        var anyone = random.Next(1, Names.Length + 1);

        if (random.Next(5) == 0)
        {
            var kind = (TableCommandKind)random.Next((int)TableCommandKind.Boot + 1);

            return (By(kind, anyone, random.Next(Names.Length + 1), random.Next(-1, 3)), new Aim(new Vec(-(60 << 16), 0), default, -1, new Vec(100 << 16, 150 << 16)));
        }

        if (!table.There.Contains(anyone))
        {
            return (By(TableCommandKind.Come, anyone), default);
        }

        if (!TableRules.IsRunning(table))
        {
            for (var seat = 0; seat < (table.Settings.Training ? 1 : 2); seat++)
            {
                if (TableRules.SeatAt(table, seat).Sitter == TableRules.Nobody)
                {
                    return (By(TableCommandKind.Sit, anyone, 0, seat), default);
                }
            }

            var presser = random.Next(table.Settings.Training ? 1 : 2);

            return (By(TableCommandKind.Start, TableRules.SeatAt(table, presser).Sitter, TableRules.SeatAt(table, 1 - presser).Sitter), default);
        }

        if (table.Game.Phase == RulesPhase.Confirming)
        {
            return (By(TableCommandKind.Confirm, TableRules.SeatAt(table, table.Seat0.Confirmed ? 1 : 0).Sitter), default);
        }

        var shooter = TableRules.SeatAt(table, table.Game.Turn).Sitter;

        if (table.Game.Phase == RulesPhase.ChoosingGroup)
        {
            return (By(TableCommandKind.ChooseGroup, shooter, 0, (int)(random.Next(2) == 0 ? BallGroup.Solids : BallGroup.Stripes)), default);
        }

        var turned = random.NextDouble() * Math.Tau;
        var length = random.Next(12, 130) * 65536.0;
        var tip = new Vec((int)(Math.Cos(turned) * length), (int)(Math.Sin(turned) * length));

        return table.Game.Phase == RulesPhase.Aiming && Table.IsInPlay(balls.Balls[0])
            ? (By(TableCommandKind.Strike, shooter), new Aim(tip, default, Aiming.Ahead(balls.Balls, 0, tip).Ball, default))
            : (By(TableCommandKind.Resign, shooter), default);
    }

    private static Draws Drawn(Random random)
    {
        var order = default(Numbers);
        var right = default(Numbers);
        var down = default(Numbers);

        for (var ball = 0; ball < 10; ball++)
        {
            order[ball] = ball < 9 ? random.Next(9 - ball) : 0;
            right[ball] = random.Next(Racks.OffSpot);
            down[ball] = random.Next(Racks.OffSpot);
        }

        return new Draws(order, right, down, 1 + random.Next(Fix.One));
    }

    [Fact]
    public void WhatCantBeIsRefused()
    {
        var writer = new WireWriter();
        TableWire.WriteBalls(writer, TablePlay.Opened(RoomRules.PlayNowSettings()), default, false);
        var bytes = writer.ToArray();

        for (var length = 0; length < bytes.Length; length++)
        {
            Assert.Throws<EndOfStreamException>(() => TableWire.ReadBalls(new WireReader(bytes.AsMemory(0, length)), GameKind.EightBall, out _, out _));
        }

        // More balls on the rail than there are.
        var railAt = bytes.Length - 5;
        Assert.Equal(0, bytes[railAt]);
        bytes[railAt] = 200;
        Assert.Throws<FormatException>(() => TableWire.ReadBalls(new WireReader(bytes), GameKind.EightBall, out _, out _));
    }
}
