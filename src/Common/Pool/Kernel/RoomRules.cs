using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The rules of a room: which table opens, where Play Now leads, when a table closes, and who has to hear a result. Pure
/// functions, proved equal to the rules as written in docs/physics-verification-plan.md (T40, T43, T45 and T46; the proofs are
/// in the proofs folder). Each table plays by <see cref="TableRules"/>, whatever happens at the others.
/// </summary>
public static class RoomRules
{
    /// <summary>The highest number a table can have. The lowest is 1.</summary>
    public const int TableCount = 255;

    /// <summary>More games than a room can ever play.</summary>
    public const long LastResult = 1L << 61;

    /// <summary>What Play Now opens: a rated game of 8-ball, untimed, with forfeits.</summary>
    //@ ensures TableRules.IsOffered(result)
    public static TableSettings PlayNowSettings() => new(GameKind.EightBall, false, true, 0, true);

    public static RoomState Open() => new(ImmutableDictionary<int, TableState>.Empty, 0, 0, ImmutableDictionary<long, Untold>.Empty);

    //@ ghost predicate Sane(room: RoomState, now: int64) { 0 <= now <= TableRules.LastTime && 0 <= room.Results && forall n :: n in room.Tables ==> TableRules.Sane(room.Tables[n]) && room.Tables[n].Now <= now && room.Tables[n].Now < TableRules.Due(room.Tables[n]) }

    /// <summary>The lowest number no open table has, or 0 when they are all taken.</summary>
    //@ ensures 0 <= result <= TableCount && (result != 0 ==> result !in room.Tables)
    public static int FreeTable(RoomState room)
    {
        //@ invariant 1 <= number <= TableCount + 1
        //@ ensures 0 <= result <= TableCount && (result != 0 ==> result !in room.Tables)
        //@ decreases TableCount + 1 - number
        for (var number = 1; number <= TableCount; number++)
        {
            if (!room.Tables.ContainsKey(number))
            {
                return number;
            }
        }

        return 0;
    }

    /// <summary>The lowest-numbered table that <paramref name="player"/> may come to now, or 0.</summary>
    //@ requires Sane(room, now)
    //@ ensures 0 <= result <= TableCount && (result != 0 ==> result in room.Tables)
    public static int TableFor(RoomState room, int player, long now)
    {
        //@ invariant 1 <= number <= TableCount + 1 && Sane(room, now)
        //@ ensures 0 <= result <= TableCount && (result != 0 ==> result in room.Tables)
        //@ decreases TableCount + 1 - number
        for (var number = 1; number <= TableCount; number++)
        {
            if (room.Tables.ContainsKey(number) && MayCome(TableRules.Advance(room.Tables[number], now), player))
            {
                return number;
            }
        }

        return 0;
    }

    //@ requires TableRules.Sane(table)
    private static bool MayCome(TableState table, int player) => TableRules.WhyNot(table, Come(player, table.Opening), Nothing()) == Refusal.None;

    /// <summary>A player opens a table with <paramref name="settings"/>. Nothing happens when the room has none free.</summary>
    //@ requires Sane(room, now) && TableRules.IsOffered(settings) && maker != TableRules.Nobody
    //@ ensures Sane(result, now) && result.Results == room.Results
    public static RoomState OpenTable(RoomState room, TableSettings settings, int maker, long now)
    {
        var number = FreeTable(room);

        if (number == 0)
        {
            return room;
        }

        var opening = TableRules.After(room.Openings);

        return room with { Tables = room.Tables.SetItem(number, TableRules.Open(opening, settings, maker, now)), Openings = opening };
    }

    /// <summary>Play Now: the player comes to the first table they may, or opens one.</summary>
    //@ requires Sane(room, now) && player != TableRules.Nobody && room.Results < LastResult - 1
    //@ ensures Sane(result, now)
    public static RoomState PlayNow(RoomState room, int player, long now)
    {
        var number = TableFor(room, player, now);

        return number == 0
            ? OpenTable(room, PlayNowSettings(), player, now)
            : Do(room, number, Come(player, room.Tables[number].Opening), Nothing(), now).Room;
    }

    /// <summary>The time at table <paramref name="number"/> is <paramref name="now"/>.</summary>
    //@ requires Sane(room, now) && number in room.Tables && room.Results < LastResult
    //@ ensures Sane(result, now) && room.Results <= result.Results <= room.Results + 1
    public static RoomState Advance(RoomState room, int number, long now) =>
        Put(room, number, room.Tables[number], TableRules.Advance(room.Tables[number], now));

    /// <summary>A command for table <paramref name="number"/>: what becomes of the room, and why it was refused if it was.</summary>
    //@ requires Sane(room, now) && command.Player != TableRules.Nobody && room.Results < LastResult - 1
    //@ ensures Sane(result.0, now) && room.Results <= result.0.Results <= room.Results + 2
    public static (RoomState Room, Refusal Why) Do(RoomState room, int number, TableCommand command, TableFacts facts, long now)
    {
        if (!room.Tables.ContainsKey(number))
        {
            return (room, Refusal.Closed);
        }

        var ready = Advance(room, number, now);

        if (!ready.Tables.ContainsKey(number))
        {
            return (ready, Refusal.Closed);
        }

        var table = ready.Tables[number];
        var why = TableRules.WhyNot(table, command, facts);

        return (Put(ready, number, table, why == Refusal.None ? TableRules.Do(table, command, facts) : TableRules.Refuse(table, command, why)), why);
    }

    /// <summary>Every ball at table <paramref name="number"/> is still.</summary>
    //@ requires Sane(room, now) && number in room.Tables && room.Results < LastResult && room.Tables[number].Now == now
    //@ requires room.Tables[number].Game.Phase == RulesPhase.Moving && -1 <= shot.FirstHit < 32
    //@ requires 0 <= room.Tables[number].Game.Fouls0 < PoolRules.LosingFoul && 0 <= room.Tables[number].Game.Fouls1 < PoolRules.LosingFoul
    //@ ensures Sane(result.0, now) && room.Results <= result.0.Results <= room.Results + 1
    public static (RoomState Room, uint Respot) ShotOver(RoomState room, int number, Shot shot, long now)
    {
        var over = TableRules.ShotOver(room.Tables[number], shot);

        return (Put(room, number, room.Tables[number], over.Table), over.Respot);
    }

    /// <summary>A player leaves the room, or loses the connection to it: every table they are at, and every invitation.</summary>
    //@ requires Sane(room, now) && player != TableRules.Nobody && room.Results < LastResult - 2 * TableCount
    //@ ensures Sane(result, now)
    public static RoomState LeaveRoom(RoomState room, int player, long now)
    {
        //@ invariant 1 <= number <= TableCount + 1 && Sane(room, now) && player != TableRules.Nobody && room.Results < LastResult - 2 * (TableCount + 1 - number)
        //@ ensures Sane(result, now)
        //@ decreases TableCount + 1 - number
        for (var number = 1; number <= TableCount; number++)
        {
            if (room.Tables.ContainsKey(number))
            {
                room = Do(room, number, Leave(player, room.Tables[number].Opening), Nothing(), now).Room;
            }
        }

        return room;
    }

    /// <summary>A player's screen has shown them a result, or they already had it.</summary>
    //@ ensures result.Results == room.Results && result.Tables == room.Tables
    public static RoomState Heard(RoomState room, long number, int player)
    {
        if (!room.News.ContainsKey(number))
        {
            return room;
        }

        var left = room.News[number].Who.Remove(player);

        return room with { News = left.IsEmpty ? room.News.Remove(number) : room.News.SetItem(number, room.News[number] with { Who = left }) };
    }

    /// <summary>
    /// A table has changed. One that is gone closes; and when its game has ended, everyone who was there has to hear how, and so
    /// has a player whose seat it was, wherever they are.
    /// </summary>
    //@ requires 0 <= room.Results < LastResult
    //@ ensures result.Results == room.Results + (if TableRules.IsRunning(before) && !TableRules.IsRunning(after) then 1 else 0)
    //@ ensures result.Tables == (if TableRules.IsClosed(after) then room.Tables - {number} else room.Tables[number := after])
    private static RoomState Put(RoomState room, int number, TableState before, TableState after)
    {
        var put = room with { Tables = TableRules.IsClosed(after) ? room.Tables.Remove(number) : room.Tables.SetItem(number, after) };

        return TableRules.IsRunning(before) && !TableRules.IsRunning(after)
            ? put with { Results = room.Results + 1, News = room.News.SetItem(room.Results + 1, new Untold(ResultOf(number, after), Hearers(before))) }
            : put;
    }

    /// <summary>What the last game at a table came to.</summary>
    public static Result ResultOf(int number, TableState table) =>
        new(number, table.Opening, table.GameNumber, table.Last0, table.Last1, table.Game.Winner, table.Settings.Rated && table.Game.Winner >= 0);

    /// <summary>Who has to hear how the game at a table ends.</summary>
    public static ImmutableHashSet<int> Hearers(TableState table) =>
        table.There.ToImmutableHashSet().Add(table.Seat0.Owner).Add(table.Seat1.Owner).Remove(TableRules.Nobody);

    private static TableCommand Come(int player, int opening) => new(TableCommandKind.Come, player, opening, 0, 0, 0, 0, false);

    private static TableCommand Leave(int player, int opening) => new(TableCommandKind.LeaveRoom, player, opening, 0, 0, 0, 0, false);

    /// <summary>Nothing for the server to find out.</summary>
    private static TableFacts Nothing() => new(false, false, false, 0);
}
