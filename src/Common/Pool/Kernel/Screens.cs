using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>
/// What each player's screen is told of a table, and what it offers them. Pure functions, proved to be what
/// docs/physics-verification-plan.md says (T16, T28, T33, T35, T43 and T45; the proofs are in the proofs folder). After every
/// change the server sends each player the table <see cref="Seen"/> by them. Their screen shows that, and offers what
/// <see cref="Offers"/> says.
/// </summary>
public static class Screens
{
    /// <summary>
    /// The table as <paramref name="viewer"/> may know it. Someone who isn't there sees who is, who sits where, the privacy, the
    /// host, whether a game is running and whose seats it keeps. Nobody hears who else is invited or booted, or that they were
    /// booted themselves while they were away, and nobody hears who goes first until both tables have confirmed the start.
    /// </summary>
    public static TableState Seen(TableState table, int viewer) => ForViewer(table.There.Contains(viewer) ? FromInside(table) : FromOutside(table), viewer);

    private static TableState FromInside(TableState table) => Plain(table) with
    {
        Game = table.Game.Phase == RulesPhase.Confirming ? table.Game with { Turn = 0 } : table.Game,
    };

    private static TableState FromOutside(TableState table) => Plain(table) with
    {
        Game = TableRules.IsRunning(table) ? PoolRules.Start(table.Settings.Kind, table.Settings.Training, 0) : TableRules.NoGame(table.Settings),
        Seat0 = TableRules.Idle(table.Seat0.Sitter) with { Owner = table.Seat0.Owner },
        Seat1 = TableRules.Idle(table.Seat1.Sitter) with { Owner = table.Seat1.Owner },
        GameNumber = 0,
        Turn = 0,
        Since = 0,
    };

    /// <summary>Without what only the server needs.</summary>
    private static TableState Plain(TableState table) => table with
    {
        Empty = 0,
        First = 0,
        Struck = false,
        Last0 = TableRules.Nobody,
        Last1 = TableRules.Nobody,
        SameStart = false,
        Requests = 0,
    };

    private static TableState ForViewer(TableState table, int viewer) => table with
    {
        Invited = Only(viewer, table.Invited.Contains(viewer) || table.Unaware.Contains(viewer)),
        Barred = Only(viewer, table.Told.Contains(viewer)),
        Told = Only(viewer, table.Told.Contains(viewer)),
        Unaware = ImmutableHashSet<int>.Empty,
        Invitations = table.Invitations.ContainsKey(viewer)
            ? ImmutableDictionary<int, ImmutableHashSet<int>>.Empty.SetItem(viewer, table.Invitations[viewer])
            : ImmutableDictionary<int, ImmutableHashSet<int>>.Empty,
    };

    /// <summary>There are balls to show: a game has begun here, now or before. Until the first one there is only the empty table.</summary>
    public static bool ShowsBalls(TableState seen) => seen.GameNumber > 1 || (seen.GameNumber == 1 && seen.Game.Phase != RulesPhase.Confirming);

    private static ImmutableHashSet<int> Only(int viewer, bool isIn) => isIn ? ImmutableHashSet<int>.Empty.Add(viewer) : ImmutableHashSet<int>.Empty;

    /// <summary>
    /// What a screen's clock shows, in milliseconds, <paramref name="elapsed"/> after the news reached it: less than there is by
    /// the time the news and the move may take, so that a move made before it shows zero is in time.
    /// </summary>
    //@ requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime
    //@ ensures 0 <= result
    public static long TimeShown(TableState seen, long elapsed)
    {
        if (!TableRules.HasClock(seen))
        {
            return 0;
        }

        var left = TableRules.TurnEnds(seen) - seen.Now - TableRules.Delay - elapsed;

        return left > 0 ? left : 0;
    }

    /// <summary>
    /// Whether a screen offers its player <paramref name="command"/>, <paramref name="elapsed"/> after the last news of the table.
    /// </summary>
    /// <param name="seen">The table, as the last news had it.</param>
    /// <param name="command">What the player would ask.</param>
    /// <param name="fits">A strike is one the controls make, or the ball fits where it is put: the screen works it out as the server does.</param>
    /// <param name="elapsed">The time since that news, in milliseconds.</param>
    //@ requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime && seen.Now + elapsed <= TableRules.LastTime
    public static bool Offers(TableState seen, TableCommand command, bool fits, long elapsed) =>
        TableRules.WhyNot(TableRules.Pass(seen, seen.Now + elapsed), command, new TableFacts(fits, false, true, 0)) == Refusal.None
        && (!IsMove(command.Kind) || !TableRules.HasClock(seen) || TimeShown(seen, elapsed) > 0);

    /// <summary>A move in the game, which its clock is for.</summary>
    public static bool IsMove(TableCommandKind kind) =>
        kind == TableCommandKind.Strike || kind == TableCommandKind.PlaceBall || kind == TableCommandKind.CallPocket || kind == TableCommandKind.ChooseGroup;

    /// <summary>
    /// The player is asked before this goes: it would end or leave a rated game of theirs that their table has confirmed. Leaving
    /// goes through a question: forfeit, ask to cancel, or stay.
    /// </summary>
    public static bool AsksFirst(TableState seen, int viewer, TableCommandKind kind) =>
        (kind == TableCommandKind.Resign || kind == TableCommandKind.Leave || kind == TableCommandKind.Stand || kind == TableCommandKind.LeaveRoom)
        && seen.Settings.Rated
        && TableRules.IsRunning(seen)
        && TableRules.SeatOf(seen, viewer) >= 0
        && TableRules.SeatAt(seen, TableRules.SeatOf(seen, viewer)).Confirmed;

    /// <summary>What <paramref name="viewer"/> is told of a command the table took, besides the table as it is now.</summary>
    /// <param name="before">The table just before.</param>
    /// <param name="command">The command.</param>
    /// <param name="viewer">The player at the screen.</param>
    //@ requires command.Kind == TableCommandKind.Refuse ==> TableRules.SeatOf(before, command.Player) >= 0
    public static Notice Told(TableState before, TableCommand command, int viewer)
    {
        if (viewer == TableRules.Nobody)
        {
            return Notice.None;
        }

        return command.Kind switch
        {
            TableCommandKind.Invite => command.Other == viewer ? Notice.Invited : Notice.None,
            TableCommandKind.Decline => before.Invitations.ContainsKey(command.Player) && before.Invitations[command.Player].Contains(viewer) ? Notice.Declined : Notice.None,
            TableCommandKind.Boot => command.Other == viewer && before.There.Contains(viewer) ? Notice.Booted : Notice.None,
            TableCommandKind.Refuse => TableRules.SeatAt(before, PoolRules.OtherSeat(TableRules.SeatOf(before, command.Player))).Owner == viewer ? Notice.WontCancel : Notice.None,
            _ => Notice.None,
        };
    }
}
