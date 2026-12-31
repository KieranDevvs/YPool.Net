using System;
using System.Collections.Immutable;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Protocol.Messages;

/// <summary>
/// A table as the server tells it to a player: the game and all around it as they may know it (<see cref="Screens.Seen"/>), and
/// the balls (<see cref="TablePlay.Seen"/>). Players go by name, and times as how long ago they were.
/// </summary>
public static class TableWire
{
    private const int PocketBits = 7;
    private const int MovingBit = 8;

    /// <summary>More players than any room holds.</summary>
    private const int MostPlayers = 100_000;

    // ---- what it was opened with ----

    public static void WriteSettings(IWireWriter output, TableSettings settings)
    {
        output.WriteByte((int)settings.Kind);
        output.WriteBoolean(settings.Training);
        output.WriteBoolean(settings.Rated);
        output.WriteInt(settings.Timer);
        output.WriteBoolean(settings.Forfeits);
    }

    /// <summary>Settings as they were sent: they may be ones the game doesn't offer (<see cref="TableRules.IsOffered"/>).</summary>
    public static TableSettings ReadSettings(IWireReader input) =>
        new((GameKind)Upto(input.ReadUnsignedByte(), (int)GameKind.NineBall), input.ReadBoolean(), input.ReadBoolean(), input.ReadInt(), input.ReadBoolean());

    // ---- the table ----

    /// <summary>Writes a table as <paramref name="viewer"/> sees it.</summary>
    /// <param name="output">Where to write it.</param>
    /// <param name="seen">What they see of it.</param>
    /// <param name="viewer">Their number.</param>
    /// <param name="players">The names behind the numbers.</param>
    public static void WriteTable(IWireWriter output, TableState seen, int viewer, PlayerNumbers players)
    {
        output.WriteInt(seen.Opening);
        output.WriteByte((int)seen.Privacy);
        output.WriteString(players.NameOf(seen.Host));
        output.WriteInt(seen.There.Length);

        foreach (var player in seen.There)
        {
            output.WriteString(players.NameOf(player));
        }

        output.WriteBoolean(seen.Invited.Contains(viewer));
        output.WriteBoolean(seen.Barred.Contains(viewer));
        var from = seen.Invitations.GetValueOrDefault(viewer, ImmutableHashSet<int>.Empty);
        output.WriteInt(from.Count);

        foreach (var host in from)
        {
            output.WriteString(players.NameOf(host));
        }

        output.WriteString(players.NameOf(seen.Seat0.Sitter));
        output.WriteString(players.NameOf(seen.Seat0.Owner));
        output.WriteString(players.NameOf(seen.Seat1.Sitter));
        output.WriteString(players.NameOf(seen.Seat1.Owner));

        if (!seen.There.Contains(viewer))
        {
            output.WriteBoolean(TableRules.IsRunning(seen));

            return;
        }

        output.WriteInt(seen.GameNumber);
        output.WriteInt(seen.Turn);
        output.WriteLong(seen.Now - seen.Since);
        WriteSeat(output, seen, seen.Seat0);
        WriteSeat(output, seen, seen.Seat1);
        WriteGame(output, seen.Game);
    }

    private static void WriteSeat(IWireWriter output, TableState seen, Seat seat)
    {
        output.WriteLong(seat.Pressed < 0 ? -1 : seen.Now - seat.Pressed);
        output.WriteBoolean(seat.Confirmed);
        output.WriteLong(seat.Kept);
        output.WriteInt(seat.Request);
        output.WriteBoolean(seat.ToLeave);
        output.WriteBoolean(seat.Refused);
    }

    private static void WriteGame(IWireWriter output, RulesState game)
    {
        output.WriteByte((int)game.Phase);
        output.WriteByte(game.Turn);
        output.WriteInt((int)game.Group0);
        output.WriteBoolean(game.BallInHand);
        output.WriteByte(game.CalledPocket);
        output.WriteByte(game.Fouls0);
        output.WriteByte(game.Fouls1);
        output.WriteInt((int)game.OnTable);
        output.WriteBoolean(game.Break);
        output.WriteBoolean(game.FoulBeforeChoice);
        output.WriteByte(game.Winner);
    }

    /// <summary>Reads what <see cref="WriteTable"/> wrote.</summary>
    /// <param name="input">Where to read it from.</param>
    /// <param name="settings">What the table was opened with.</param>
    /// <param name="viewer">The player at this screen.</param>
    /// <param name="players">This screen's numbers for the names.</param>
    /// <param name="now">The time by this screen's clock.</param>
    public static TableState ReadTable(IWireReader input, TableSettings settings, int viewer, PlayerNumbers players, long now)
    {
        var opening = input.ReadInt();
        var privacy = (TablePrivacy)input.ReadByte();
        var host = players.Of(input.ReadString());
        var there = ReadPlayers(input, players);
        var invited = input.ReadBoolean();
        var barred = input.ReadBoolean();
        var from = ReadPlayers(input, players);
        var seat0 = ReadSitter(input, players);
        var seat1 = ReadSitter(input, players);
        var isThere = there.Contains(viewer);
        var gameNumber = 0;
        var turn = 0;
        var since = now;
        RulesState game;

        if (isThere)
        {
            gameNumber = input.ReadInt();
            turn = input.ReadInt();
            since = now - input.ReadLong();
            seat0 = ReadSeat(input, seat0, now);
            seat1 = ReadSeat(input, seat1, now);
            game = ReadGame(input, settings);
        }
        else
        {
            game = input.ReadBoolean() ? PoolRules.Start(settings.Kind, settings.Training, 0) : TableRules.NoGame(settings);
        }

        return new TableState(
            opening,
            settings,
            now,
            privacy,
            host,
            there,
            Only(viewer, invited),
            Only(viewer, barred),
            Only(viewer, barred),
            ImmutableHashSet<int>.Empty,
            from.IsEmpty ? ImmutableDictionary<int, ImmutableHashSet<int>>.Empty : ImmutableDictionary<int, ImmutableHashSet<int>>.Empty.Add(viewer, from.ToImmutableHashSet()),
            seat0,
            seat1,
            game,
            gameNumber,
            turn,
            since,
            0,
            0,
            false,
            TableRules.Nobody,
            TableRules.Nobody,
            false,
            0);
    }

    private static ImmutableHashSet<int> Only(int viewer, bool isIn) => isIn ? ImmutableHashSet<int>.Empty.Add(viewer) : ImmutableHashSet<int>.Empty;

    private static ImmutableArray<int> ReadPlayers(IWireReader input, PlayerNumbers players)
    {
        var count = Upto(input.ReadInt(), MostPlayers);
        var numbers = ImmutableArray.CreateBuilder<int>(count);

        for (var i = 0; i < count; i++)
        {
            numbers.Add(players.Of(input.ReadString()));
        }

        return numbers.MoveToImmutable();
    }

    private static Seat ReadSitter(IWireReader input, PlayerNumbers players)
    {
        var sitter = players.Of(input.ReadString());

        return TableRules.Idle(sitter) with { Owner = players.Of(input.ReadString()) };
    }

    private static Seat ReadSeat(IWireReader input, Seat seat, long now)
    {
        var pressed = input.ReadLong();

        return seat with
        {
            Pressed = pressed < 0 ? -1 : Math.Max(now - pressed, 0),
            Confirmed = input.ReadBoolean(),
            Kept = input.ReadLong(),
            Request = input.ReadInt(),
            ToLeave = input.ReadBoolean(),
            Refused = input.ReadBoolean(),
        };
    }

    private static RulesState ReadGame(IWireReader input, TableSettings settings) => new(
        settings.Kind,
        settings.Training,
        (RulesPhase)input.ReadByte(),
        input.ReadByte(),
        (BallGroup)input.ReadInt(),
        input.ReadBoolean(),
        input.ReadByte(),
        input.ReadByte(),
        input.ReadByte(),
        (uint)input.ReadInt(),
        input.ReadBoolean(),
        input.ReadBoolean(),
        input.ReadByte());

    // ---- the balls ----

    /// <summary>
    /// Writes the balls: where each is, and how it moves if it does; the rail; how the game was dealt; and the shot, if one is on,
    /// so that whoever comes in sees the rest of it as everybody else does. Without a shot they are still: a game that ends in the
    /// middle of one stops them where they are.
    /// </summary>
    public static void WriteBalls(IWireWriter output, in TableBalls table, in RailState rail, bool isMoving)
    {
        for (var ball = 0; ball < Table.Count; ball++)
        {
            WriteBall(output, table.Balls[ball], isMoving);
        }

        output.WriteByte(rail.Out);

        for (var number = 0; number < rail.Out; number++)
        {
            output.WriteByte(rail.Line[number].Ball);
            output.WriteInt(rail.Line[number].X);
        }

        output.WriteByte(rail.Waiting);

        for (var number = 0; number < rail.Waiting; number++)
        {
            output.WriteByte(rail.Queue[number]);
        }

        output.WriteByte(rail.Ticks);
        output.WriteInt(table.Deal.Power);

        // Not dealt, or not told yet.
        if (table.Deal.Power != 0)
        {
            WriteNumbers(output, table.Deal.Spots);
            WriteNumbers(output, table.Deal.Right);
            WriteNumbers(output, table.Deal.Down);
        }

        output.WriteBoolean(isMoving);

        if (isMoving)
        {
            WriteStroke(output, table.Stroke);
        }
    }

    private static void WriteBall(IWireWriter output, in Ball ball, bool isMoving)
    {
        var moves = isMoving && Table.IsInPlay(ball) && ball != WholeShot.Resting(ball.Place);
        output.WriteByte((ball.Pocket + 1) | (moves ? MovingBit : 0));

        if (Table.IsInPlay(ball))
        {
            WriteVec(output, ball.Place);
        }

        if (moves)
        {
            WriteVec(output, ball.Motion.Velocity);
            WriteVec(output, ball.Motion.Roll);
            output.WriteInt(ball.Motion.Spin);
            output.WriteBoolean(ball.Motion.Sliding);
            output.WriteInt(ball.Slide.Ticks);
            output.WriteInt(ball.Slide.NextMark);
            WriteVec(output, ball.Slide.LastVelocity);
            WriteVec(output, ball.Slide.LastRoll);
            WriteVec(output, ball.Slide.MarkVelocity);
            WriteVec(output, ball.Slide.MarkRoll);
        }
    }

    private static void WriteNumbers(IWireWriter output, in Numbers numbers)
    {
        foreach (var number in (ReadOnlySpan<int>)numbers)
        {
            output.WriteInt(number);
        }
    }

    private static void WriteStroke(IWireWriter output, Stroke stroke)
    {
        output.WriteBoolean(stroke.Boost.On);
        output.WriteBoolean(stroke.Boost.Pending);
        output.WriteInt(stroke.Boost.Factor);
        output.WriteByte(stroke.Report.FirstHit);
        output.WriteBoolean(stroke.Report.Cushion);
        output.WriteInt((int)stroke.Report.Potted);
        output.WriteByte(stroke.Report.EightPocket);
        output.WriteByte(stroke.Struck);
        output.WriteInt(stroke.Tick);
    }

    /// <summary>Reads what <see cref="WriteBalls"/> wrote. Gives whether a shot is on.</summary>
    public static bool ReadBalls(IWireReader input, GameKind kind, out TableBalls table, out RailState rail)
    {
        var balls = default(Balls);

        for (var ball = 0; ball < Table.Count; ball++)
        {
            balls[ball] = ReadBall(input);
        }

        rail = ReadRail(input);
        var deal = new Deal(Racks.InOrder(), default, default, input.ReadInt());

        if (deal.Power != 0)
        {
            deal = new Deal(ReadNumbers(input, 10), ReadNumbers(input, Racks.OffSpot), ReadNumbers(input, Racks.OffSpot), deal.Power);
        }

        var isMoving = input.ReadBoolean();
        var stroke = isMoving ? ReadStroke(input) : new Stroke(new Boost(false, false, Fix.One), Reports.Nothing(), PoolRules.CueBall, 0);
        table = new TableBalls(balls, RackOf(kind, deal), deal, stroke);

        return isMoving;
    }

    private static Balls RackOf(GameKind kind, Deal deal)
    {
        var balls = default(Balls);

        if (kind == GameKind.NineBall)
        {
            Racks.NineBall(ref balls, deal.Spots, deal.Right, deal.Down, 0);
        }
        else
        {
            Racks.EightBall(ref balls, 0);
        }

        return balls;
    }

    private static Ball ReadBall(IWireReader input)
    {
        var flags = input.ReadUnsignedByte();
        var pocket = (flags & PocketBits) - 1;

        if (pocket >= 0)
        {
            return WholeShot.Resting(pocket < Pockets.Count ? Pockets.Centre(pocket) : default) with { Pocket = pocket };
        }

        var place = ReadVec(input);

        if ((flags & MovingBit) == 0)
        {
            return WholeShot.Resting(place);
        }

        var velocity = ReadVec(input);
        var motion = new Motion(velocity, ReadVec(input), input.ReadInt(), input.ReadBoolean());
        var slide = new Slide(input.ReadInt(), input.ReadInt(), ReadVec(input), ReadVec(input), ReadVec(input), ReadVec(input));

        return new Ball(place, motion, slide, Table.InPlay);
    }

    private static RailState ReadRail(IWireReader input)
    {
        var line = default(RailLine);
        var queue = default(RailQueue);
        var count = Upto(input.ReadUnsignedByte(), Rail.Room);

        for (var number = 0; number < count; number++)
        {
            var ball = Upto(input.ReadUnsignedByte(), Table.Count - 1);
            line[number] = new RailBall(ball, input.ReadInt());
        }

        var waiting = Upto(input.ReadUnsignedByte(), Rail.Room - count);

        for (var number = 0; number < waiting; number++)
        {
            queue[number] = Upto(input.ReadUnsignedByte(), Table.Count - 1);
        }

        return new RailState(line, count, queue, waiting, Upto(input.ReadUnsignedByte(), Rail.Interval));
    }

    private static Numbers ReadNumbers(IWireReader input, int limit)
    {
        var numbers = default(Numbers);

        for (var i = 0; i < 10; i++)
        {
            numbers[i] = Upto(input.ReadInt(), limit - 1);
        }

        return numbers;
    }

    private static Stroke ReadStroke(IWireReader input)
    {
        var boost = new Boost(input.ReadBoolean(), input.ReadBoolean(), input.ReadInt());
        var report = new Report(input.ReadByte(), input.ReadBoolean(), (uint)input.ReadInt(), input.ReadByte());

        return new Stroke(boost, report, input.ReadUnsignedByte(), input.ReadInt());
    }

    // ---- the cue ----

    public static void WriteCue(IWireWriter output, CueView view)
    {
        output.WriteInt(view.Shot);
        output.WriteByte(view.Ball);
        WriteVec(output, view.Cue);
        output.WriteInt(view.Pull);
        WriteVec(output, view.Mark);
    }

    /// <summary>A cue and a spin mark as they were sent: they may be ones no player's controls make.</summary>
    public static CueView ReadCue(IWireReader input) => new(input.ReadInt(), input.ReadByte(), ReadVec(input), input.ReadInt(), ReadVec(input));

    /// <summary>Two numbers: a place, or a way and how far.</summary>
    public static void WriteVec(IWireWriter output, Vec vec)
    {
        output.WriteInt(vec.X);
        output.WriteInt(vec.Y);
    }

    public static Vec ReadVec(IWireReader input)
    {
        var x = input.ReadInt();

        return new Vec(x, input.ReadInt());
    }

    private static int Upto(int value, int most) => value >= 0 && value <= most ? value : throw new FormatException($"{value} isn't from 0 to {most}");
}
