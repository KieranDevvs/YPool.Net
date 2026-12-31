using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The rules around a game: seats, starting, the clock, ending early, the host. Pure functions, proved equal to the rules as
/// written in docs/physics-verification-plan.md (T33 to T37, T40, T42 and T43; the proofs are in the proofs folder).
/// The server first brings the table up to date (<see cref="Advance"/>), then asks <see cref="WhyNot"/> about a command, and
/// only then does it (<see cref="Do"/>). A screen asks <see cref="WhyNot"/> too, to know what to offer.
/// </summary>
public static class TableRules
{
    public const int Nobody = 0;

    /// <summary>What a shot with ball in hand gets on a timed table.</summary>
    public const long BallInHandTime = 180_000;

    /// <summary>
    /// The longest that the news of a turn and the move made in it may take together, and still count. A screen's clock runs
    /// out this much before the server's.
    /// </summary>
    public const long Delay = 1_000;

    /// <summary>How long a player may keep the other one waiting before that one can end the game.</summary>
    public const long Patience = 180_000 + Delay;

    /// <summary>How long a rated game waits once both players have left.</summary>
    public const long ComeBackTime = 180_000;

    /// <summary>How long pressing start counts.</summary>
    public const long PressTime = 180_000;

    /// <summary>How long both tables have to confirm a start.</summary>
    public const long ConfirmTime = 10_000;

    public const int ShortestTimer = 5;
    public const int LongestTimer = 99;

    /// <summary>Later than any time there is.</summary>
    public const long Never = long.MaxValue;

    public const long LastTime = 1L << 61;

    /// <summary>The time for a press that wasn't made.</summary>
    private const long NotPressed = -1;

    private const int SolidsNamed = (int)BallGroup.Solids;
    private const int StripesNamed = (int)BallGroup.Stripes;
    private const int BallCount = 16;

    /// <summary>Whether a table can be opened with these settings.</summary>
    public static bool IsOffered(TableSettings settings) =>
        settings.Training
            ? !settings.Rated && settings.Timer == 0
            : settings.Timer == 0 || (settings.Timer >= ShortestTimer && settings.Timer <= LongestTimer);

    /// <summary>A table as it opens: its maker is there, and is the host.</summary>
    //@ requires 0 <= now <= LastTime && IsOffered(settings)
    //@ ensures Sane(result) && result.Now == now < Due(result)
    public static TableState Open(int opening, TableSettings settings, int maker, long now) => new(
        opening,
        settings,
        now,
        TablePrivacy.Public,
        maker,
        ImmutableArray<int>.Empty.Add(maker),
        ImmutableHashSet<int>.Empty.Add(maker),
        ImmutableHashSet<int>.Empty,
        ImmutableHashSet<int>.Empty,
        ImmutableHashSet<int>.Empty,
        ImmutableDictionary<int, ImmutableHashSet<int>>.Empty,
        Idle(Nobody),
        Idle(Nobody),
        NoGame(settings),
        0,
        0,
        now,
        now,
        0,
        false,
        Nobody,
        Nobody,
        false,
        0);

    /// <summary>Nobody is there and no game is being kept: the table is gone, and what it knew forgotten.</summary>
    public static bool IsClosed(TableState table) => table.There.IsEmpty && !(table.Settings.Rated && IsRunning(table));

    public static bool IsRunning(TableState table) => table.Game.Phase != RulesPhase.Over;

    /// <summary>Both players' tables have confirmed the start of the game that is running.</summary>
    public static bool IsConfirmed(TableState table) => IsRunning(table) && table.Game.Phase != RulesPhase.Confirming;

    /// <summary>The game waits for a player to strike or choose a group.</summary>
    public static bool IsWaiting(TableState table) => table.Game.Phase == RulesPhase.Aiming || table.Game.Phase == RulesPhase.ChoosingGroup;

    //@ requires seat in {0, 1}
    public static Seat SeatAt(TableState table, int seat) => seat == 0 ? table.Seat0 : table.Seat1;

    /// <summary>Where <paramref name="player"/> is sitting, or -1.</summary>
    //@ ensures -1 <= result <= 1
    public static int SeatOf(TableState table, int player) =>
        player == Nobody ? -1 : table.Seat0.Sitter == player ? 0 : table.Seat1.Sitter == player ? 1 : -1;

    /// <summary>A seat at a rated game is kept for <paramref name="player"/>, or they are in it.</summary>
    public static bool HasPlace(TableState table, int player) =>
        player != Nobody && table.Settings.Rated && IsRunning(table) && (table.Seat0.Owner == player || table.Seat1.Owner == player);

    // ---- the clock ----

    /// <summary>The time the turn's player gets, on a timed table.</summary>
    //@ requires 0 <= table.Settings.Timer <= LongestTimer
    //@ ensures 0 <= result <= BallInHandTime
    public static long TurnTime(TableState table) => table.Game.BallInHand ? BallInHandTime : (long)table.Settings.Timer * 1_000;

    public static bool HasClock(TableState table) => !table.Settings.Training && table.Settings.Timer > 0 && IsWaiting(table);

    /// <summary>Both players have left a rated game.</summary>
    public static bool IsDeserted(TableState table) =>
        table.Settings.Rated && IsConfirmed(table) && table.Seat0.Sitter == Nobody && table.Seat1.Sitter == Nobody;

    /// <summary>When the table next changes by itself: a turn runs out, a start isn't confirmed, a deserted game is given up.</summary>
    //@ ghost predicate Sane(table: TableState) { 0 <= table.Now <= LastTime && 0 <= table.Since <= table.Now && 0 <= table.Empty <= table.Now && 0 <= table.Seat0.Kept <= table.Now && 0 <= table.Seat1.Kept <= table.Now && IsOffered(table.Settings) }
    //@ requires Sane(table)
    //@ ensures 0 < result <= Never
    public static long Due(TableState table) =>
        table.Game.Phase == RulesPhase.Confirming
            ? table.Since + ConfirmTime
            : Earlier(TurnEnds(table), GivenUp(table));

    //@ requires Sane(table)
    //@ ensures table.Since < result <= Never
    public static long TurnEnds(TableState table) => HasClock(table) ? table.Since + TurnTime(table) : Never;

    //@ requires Sane(table)
    //@ ensures table.Empty < result <= Never
    public static long GivenUp(TableState table) => IsDeserted(table) ? table.Empty + ComeBackTime : Never;

    /// <summary>The player whose <paramref name="seat"/> it is keeps the other one, who is there, waiting.</summary>
    //@ requires seat in {0, 1}
    public static bool KeepsWaiting(TableState table, int seat) =>
        !table.Settings.Training
        && IsConfirmed(table)
        && SeatAt(table, PoolRules.OtherSeat(seat)).Sitter != Nobody
        && (table.Settings.Timer > 0 ? SeatAt(table, seat).Sitter == Nobody : IsWaiting(table) && table.Game.Turn == seat);

    /// <summary>The player in <paramref name="seat"/> may end the game alone: the other one has kept them waiting too long.</summary>
    //@ requires seat in {0, 1}
    public static bool MayEndAlone(TableState table, int seat) =>
        !table.Settings.Training
        && IsWaiting(table)
        && SeatAt(table, seat).Sitter != Nobody
        && SeatAt(table, PoolRules.OtherSeat(seat)).Kept >= Patience;

    /// <summary>The player in <paramref name="seat"/> has pressed start, and it still counts.</summary>
    //@ requires seat in {0, 1} && Sane(table)
    public static bool HasPressed(TableState table, int seat) =>
        SeatAt(table, seat).Pressed >= 0 && table.Now - SeatAt(table, seat).Pressed < PressTime;

    /// <summary>The table at <paramref name="now"/>, with everything done that was due by then, each at its own time.</summary>
    //@ requires Sane(table) && table.Now <= now <= LastTime && table.Now < Due(table)
    //@ ensures Sane(result) && result.Now == now && now < Due(result)
    public static TableState Advance(TableState table, long now)
    {
        //@ invariant Sane(table) && table.Now <= now <= LastTime && table.Now < Due(table)
        //@ ensures Sane(result) && result.Now == now && now < Due(result)
        //@ decreases if Due(table) <= now then now - table.Since + 1 else 0
        while (Due(table) <= now)
        {
            table = Elapse(Pass(table, Due(table)));
        }

        return Pass(table, now);
    }

    /// <summary>Time goes by, and nothing else happens.</summary>
    //@ requires Sane(table) && table.Now <= now <= LastTime
    //@ ensures Sane(result) && result.Now == now && Due(result) == Due(table) && result.Since == table.Since
    public static TableState Pass(TableState table, long now) => table with
    {
        Now = now,
        Seat0 = KeepsWaiting(table, 0) ? table.Seat0 with { Kept = table.Seat0.Kept + (now - table.Now) } : table.Seat0,
        Seat1 = KeepsWaiting(table, 1) ? table.Seat1 with { Kept = table.Seat1.Kept + (now - table.Now) } : table.Seat1,
    };

    /// <summary>What was due now happens.</summary>
    //@ requires Sane(table) && Due(table) == table.Now
    //@ ensures Sane(result) && result.Now == table.Now < Due(result) && (Due(result) == Never || result.Since == table.Now)
    private static TableState Elapse(TableState table) =>
        table.Game.Phase == RulesPhase.Confirming || GivenUp(table) <= table.Now
            ? End(table, PoolRules.Cancel(table.Game))
            : NewTurn(WithoutRequests(table) with { Game = PoolRules.TimeOut(table.Game) });

    // ---- what a command is refused for ----

    /// <summary>Why the table refuses <paramref name="command"/> as it stands, or <see cref="Refusal.None"/>.</summary>
    //@ requires Sane(table)
    public static Refusal WhyNot(TableState table, TableCommand command, TableFacts facts)
    {
        if (command.Opening != table.Opening || IsClosed(table))
        {
            return Refusal.Closed;
        }

        return command.Kind switch
        {
            TableCommandKind.Come => WhyNotCome(table, command.Player),
            TableCommandKind.Accept => !table.Invitations.ContainsKey(command.Player) ? Refusal.NoInvitation
                : table.There.Contains(command.Player) ? Refusal.None
                : WhyNotCome(table, command.Player),
            TableCommandKind.Decline => table.Invitations.ContainsKey(command.Player) ? Refusal.None : Refusal.NoInvitation,
            TableCommandKind.Leave => table.There.Contains(command.Player) ? Refusal.None : Refusal.NotThere,
            TableCommandKind.LeaveRoom => Refusal.None,
            TableCommandKind.Sit => WhyNotSit(table, command.Player, command.Choice),
            TableCommandKind.SetPrivacy => WhyNotSetPrivacy(table, command),
            TableCommandKind.Invite => WhyNotInvite(table, command, facts),
            TableCommandKind.Boot => WhyNotBoot(table, command),
            _ => WhyNotPlay(table, command, facts),
        };
    }

    private static Refusal WhyNotCome(TableState table, int player) =>
        table.There.Contains(player) ? Refusal.AlreadyThere
        : HasPlace(table, player) ? Refusal.None
        : table.Barred.Contains(player) ? Refusal.Barred
        : table.Privacy == TablePrivacy.Private && !table.Invited.Contains(player) ? Refusal.NotInvited
        : Refusal.None;

    private static Refusal WhyNotSit(TableState table, int player, int seat)
    {
        if (!table.There.Contains(player))
        {
            return Refusal.NotThere;
        }

        if (seat < 0 || seat > (table.Settings.Training ? 0 : 1))
        {
            return Refusal.NoSuchSeat;
        }

        if (SeatOf(table, player) >= 0)
        {
            return Refusal.AlreadySeated;
        }

        if (SeatAt(table, seat).Sitter != Nobody)
        {
            return Refusal.SeatTaken;
        }

        if (table.Settings.Rated && IsRunning(table))
        {
            return SeatAt(table, seat).Owner == player ? Refusal.None : Refusal.SeatKept;
        }

        return table.Privacy != TablePrivacy.Public && !table.Invited.Contains(player) ? Refusal.NotInvited : Refusal.None;
    }

    /// <summary>What only a player in a seat can ask.</summary>
    //@ requires Sane(table)
    private static Refusal WhyNotPlay(TableState table, TableCommand command, TableFacts facts)
    {
        var seat = SeatOf(table, command.Player);

        if (seat < 0)
        {
            return table.There.Contains(command.Player) ? Refusal.NotSeated : Refusal.NotThere;
        }

        if (command.Kind == TableCommandKind.Stand)
        {
            return Refusal.None;
        }

        if (command.Kind == TableCommandKind.Start)
        {
            return IsRunning(table) ? Refusal.GameRunning
                : !table.Settings.Training && (command.Other == Nobody || SeatAt(table, PoolRules.OtherSeat(seat)).Sitter != command.Other) ? Refusal.NobodyOpposite
                : Refusal.None;
        }

        if (!IsRunning(table) || command.Game != table.GameNumber)
        {
            return Refusal.NoGame;
        }

        if (command.Kind == TableCommandKind.Confirm)
        {
            return table.Game.Phase == RulesPhase.Confirming && !SeatAt(table, seat).Confirmed ? Refusal.None : Refusal.NotAllowed;
        }

        if (!IsConfirmed(table))
        {
            return Refusal.NoGame;
        }

        return command.Kind switch
        {
            TableCommandKind.Resign => Refusal.None,
            TableCommandKind.Rerack => table.Settings.Training ? Refusal.None : Refusal.NotAllowed,
            TableCommandKind.Strike or TableCommandKind.PlaceBall or TableCommandKind.CallPocket or TableCommandKind.ChooseGroup => WhyNotMove(table, command, facts, seat),
            _ => table.Settings.Training ? Refusal.NotAllowed : WhyNotCancel(table, command, seat),
        };
    }

    /// <summary>A move in the game itself.</summary>
    //@ requires seat in {0, 1}
    private static Refusal WhyNotMove(TableState table, TableCommand command, TableFacts facts, int seat)
    {
        if (command.Turn != table.Turn)
        {
            return Refusal.TooLate;
        }

        var allowed = command.Kind switch
        {
            TableCommandKind.Strike => IsBall(command.Choice) && PoolRules.MayStrike(table.Game, seat, command.Choice) && facts.Fits,
            TableCommandKind.PlaceBall => IsBall(command.Choice) && PoolRules.MayPlace(table.Game, seat, command.Choice) && facts.Fits,
            TableCommandKind.CallPocket => PoolRules.MayCall(table.Game, seat, command.Choice),
            _ => PoolRules.MayChoose(table.Game, seat, GroupNamed(command.Choice)),
        };

        return allowed ? Refusal.None : Refusal.NotAllowed;
    }

    /// <summary>Ending a game before its time, with the opponent's yes or without it.</summary>
    //@ requires seat in {0, 1}
    private static Refusal WhyNotCancel(TableState table, TableCommand command, int seat)
    {
        var other = SeatAt(table, PoolRules.OtherSeat(seat));

        return command.Kind switch
        {
            TableCommandKind.AskToCancel => SeatAt(table, seat).Request != 0 ? Refusal.AskedAlready
                : SeatAt(table, seat).Refused ? Refusal.RefusedAlready
                : Refusal.None,
            TableCommandKind.Agree or TableCommandKind.Refuse => other.Request != 0 && other.Request == command.Choice ? Refusal.None : Refusal.NoRequest,
            _ => !MayEndAlone(table, seat) || command.Other != other.Owner ? Refusal.NotYet
                : command.Kind == TableCommandKind.Forfeit && !table.Settings.Forfeits ? Refusal.NoForfeits
                : Refusal.None,
        };
    }

    private static bool IsHost(TableState table, int player) => player != Nobody && table.Host == player;

    private static Refusal WhyNotSetPrivacy(TableState table, TableCommand command) =>
        !IsHost(table, command.Player) ? Refusal.NotHost
        : command.Choice < 0 || command.Choice > 2 ? Refusal.NotAllowed
        : Refusal.None;

    private static Refusal WhyNotInvite(TableState table, TableCommand command, TableFacts facts) =>
        !IsHost(table, command.Player) ? Refusal.NotHost
        : command.Other == command.Player ? Refusal.Yourself
        : command.Other == Nobody || !facts.Reaches ? Refusal.NotReached
        : Refusal.None;

    private static Refusal WhyNotBoot(TableState table, TableCommand command) =>
        !IsHost(table, command.Player) ? Refusal.NotHost
        : command.Other == command.Player || command.Other == Nobody ? Refusal.Yourself
        : table.Settings.Rated && IsConfirmed(table) ? Refusal.RatedGameRunning
        : Refusal.None;

    // ---- what a command does ----

    /// <summary>The table after <paramref name="command"/>, which it doesn't refuse.</summary>
    //@ requires Sane(table) && table.Now < Due(table) && command.Player != Nobody && WhyNot(table, command, facts) == Refusal.None
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    public static TableState Do(TableState table, TableCommand command, TableFacts facts)
    {
        var player = command.Player;
        var seat = SeatOf(table, player);

        return command.Kind switch
        {
            TableCommandKind.Come => Come(table, player),
            TableCommandKind.Accept => table.There.Contains(player) ? WithoutInvitation(table, player) : Come(table, player),
            TableCommandKind.Decline => WithoutInvitation(table, player),
            TableCommandKind.Leave => Leave(table, player),
            TableCommandKind.LeaveRoom => WithoutInvitation(table.There.Contains(player) ? Leave(table, player) : table, player),
            TableCommandKind.Sit => Sit(table, player, command.Choice),
            TableCommandKind.Stand => Stand(table, seat),
            TableCommandKind.Start => Press(table, seat, facts.Draw),
            TableCommandKind.Confirm => Confirm(table, seat),
            TableCommandKind.Strike => Strike(table, seat, command.Choice, facts.IsBreak),
            TableCommandKind.PlaceBall => table with { Game = PoolRules.Place(table.Game, seat, command.Choice) },
            TableCommandKind.CallPocket => table with { Game = PoolRules.CallPocket(table.Game, seat, command.Choice) },
            TableCommandKind.ChooseGroup => NewTurn(NoLongerKept(table, seat) with { Game = PoolRules.ChooseGroup(table.Game, seat, GroupNamed(command.Choice)) }),
            TableCommandKind.Rerack => NewTurn(table with { Game = PoolRules.Rerack(table.Game) }),
            TableCommandKind.Resign => End(table, PoolRules.Resign(table.Game, seat)),
            TableCommandKind.AskToCancel => Ask(table, seat, command.ToLeave),
            TableCommandKind.Agree or TableCommandKind.CancelAlone => End(table, PoolRules.Cancel(table.Game)),
            TableCommandKind.Refuse => WithSeat(table, PoolRules.OtherSeat(seat), WithoutRequest(SeatAt(table, PoolRules.OtherSeat(seat))) with { Refused = true }),
            TableCommandKind.Forfeit => End(table, PoolRules.Resign(table.Game, PoolRules.OtherSeat(seat))),
            TableCommandKind.SetPrivacy => table with { Privacy = PrivacyNamed(command.Choice) },
            TableCommandKind.Invite => Invite(table, command.Other),
            _ => Boot(table, command.Other),
        };
    }

    /// <summary>The table after a refusal: a player who was turned away knows from then on that they were booted.</summary>
    //@ ensures Sane(table) ==> Sane(result)
    public static TableState Refuse(TableState table, TableCommand command, Refusal why) =>
        why == Refusal.Barred ? table with { Told = table.Told.Add(command.Player), Unaware = table.Unaware.Remove(command.Player) } : table;

    /// <summary>The table once every ball is still, and the balls that go back to their spots.</summary>
    //@ requires Sane(table) && table.Now < Due(table) && table.Game.Phase == RulesPhase.Moving && -1 <= shot.FirstHit < 32
    //@ requires 0 <= table.Game.Fouls0 < PoolRules.LosingFoul && 0 <= table.Game.Fouls1 < PoolRules.LosingFoul
    //@ ensures Sane(result.0) && result.0.Now == table.Now < Due(result.0)
    public static (TableState Table, uint Respot) ShotOver(TableState table, Shot shot)
    {
        var judged = PoolRules.Judge(table.Game, shot);

        return (judged.State.Phase == RulesPhase.Over ? End(table, judged.State) : NewTurn(WithoutRequests(table) with { Game = judged.State }), judged.Respot);
    }

    //@ requires Sane(table) && table.Now < Due(table)
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Come(TableState table, int player) => WithoutInvitation(table, player) with
    {
        There = table.There.Add(player),
        Host = table.There.IsEmpty ? player : table.Host,
        Invited = table.There.IsEmpty ? table.Invited.Add(player) : table.Invited,
    };

    //@ requires Sane(table) && table.Now < Due(table)
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Leave(TableState table, int player) =>
        TakeOff(SeatOf(table, player) >= 0 ? Stand(table, SeatOf(table, player)) : table, player);

    /// <summary>The player in <paramref name="seat"/> stands up. A start their own table hasn't confirmed is off.</summary>
    //@ requires Sane(table) && table.Now < Due(table) && seat in {0, 1}
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Stand(TableState table, int seat) => EmptySeat(
        table.Game.Phase == RulesPhase.Confirming && !SeatAt(table, seat).Confirmed ? End(table, PoolRules.Cancel(table.Game)) : table,
        seat);

    //@ requires Sane(table) && table.Now < Due(table) && seat in {0, 1}
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState EmptySeat(TableState table, int seat) =>
        WithSeat(WithoutPresses(table), seat, SeatAt(WithoutPresses(table), seat) with { Sitter = Nobody }) with { Empty = table.Now };

    /// <summary>Takes <paramref name="player"/> off the table, if they are there. The host's part passes to whoever has been there longest.</summary>
    //@ requires Sane(table) && table.Now < Due(table)
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState TakeOff(TableState table, int player)
    {
        if (!table.There.Contains(player))
        {
            return table;
        }

        var up = SeatOf(table, player) >= 0 ? EmptySeat(table, SeatOf(table, player)) : table;
        var there = up.There.Remove(player);

        if (there.IsEmpty)
        {
            return up with { There = there, Host = Nobody };
        }

        return up.Host == player ? up with { There = there, Host = there[0], Invited = up.Invited.Add(there[0]) } : up with { There = there };
    }

    //@ requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && player != Nobody
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Sit(TableState table, int player, int seat)
    {
        var sat = WithoutPresses(table) with { Invited = table.Invited.Add(player) };
        var mine = SeatAt(sat, seat);

        if (!IsRunning(table))
        {
            return WithSeat(sat, seat, mine with { Sitter = player });
        }

        if (mine.Owner == player)
        {
            return WithSeat(sat, seat, mine with { Sitter = player, Kept = table.Settings.Timer > 0 ? 0 : mine.Kept });
        }

        // Someone new takes the game on: no wait counts against or for the one before them, a turn of theirs starts afresh, and
        // if both tables haven't confirmed the start yet, theirs has to as well.
        var other = SeatAt(sat, PoolRules.OtherSeat(seat));
        var taken = WithSeat(
            WithSeat(sat, seat, new Seat(player, player, NotPressed, IsConfirmed(table) && mine.Confirmed, 0, 0, false, false)),
            PoolRules.OtherSeat(seat),
            WithoutRequest(other) with { Kept = 0 });

        return table.Game.Phase == RulesPhase.Confirming || (IsWaiting(table) && table.Game.Turn == seat) ? NewTurn(taken) : taken;
    }

    //@ requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && !IsRunning(table)
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Press(TableState table, int seat, int draw)
    {
        if (table.Settings.Training || !table.Settings.Rated || HasPressed(table, PoolRules.OtherSeat(seat)))
        {
            return Start(table, draw == 0 ? 0 : 1);
        }

        return WithSeat(table, seat, SeatAt(table, seat) with { Pressed = table.Now });
    }

    /// <summary>
    /// A game starts. If the same two played the last one, the other player goes first this time; but if that one was cancelled
    /// before anyone struck, it starts again as it was.
    /// </summary>
    //@ requires Sane(table) && draw in {0, 1}
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Start(TableState table, int draw)
    {
        var again = PlayedLast(table) && !table.Struck && table.Game.Winner < 0;
        var hadFirst = table.First == 0 ? table.Last0 : table.Last1;
        var first = table.Settings.Training ? 0
            : !PlayedLast(table) ? draw
            : (hadFirst == table.Seat0.Sitter) == again ? 0
            : 1;

        return NewTurn(table with
        {
            Game = PoolRules.Start(table.Settings.Kind, table.Settings.Training, first),
            GameNumber = After(table.GameNumber),
            Seat0 = Idle(table.Seat0.Sitter) with { Owner = table.Seat0.Sitter },
            Seat1 = Idle(table.Seat1.Sitter) with { Owner = table.Seat1.Sitter },
            First = first,
            Struck = false,
            SameStart = again,
        });
    }

    /// <summary>The two who are sitting there played the last game too.</summary>
    public static bool PlayedLast(TableState table) =>
        !table.Settings.Training
        && ((table.Last0 == table.Seat0.Sitter && table.Last1 == table.Seat1.Sitter) || (table.Last0 == table.Seat1.Sitter && table.Last1 == table.Seat0.Sitter));

    //@ requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && SeatAt(table, seat).Sitter != Nobody
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Confirm(TableState table, int seat)
    {
        var confirmed = WithSeat(table, seat, SeatAt(table, seat) with { Confirmed = true });

        return SeatAt(table, PoolRules.OtherSeat(seat)).Confirmed ? NewTurn(confirmed with { Game = PoolRules.Confirm(table.Game) }) : confirmed;
    }

    //@ requires Sane(table) && table.Now < Due(table) && seat in {0, 1} && 0 <= ball < 32 && PoolRules.MayStrike(table.Game, seat, ball)
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Strike(TableState table, int seat, int ball, bool isBreak)
    {
        var struck = NoLongerKept(WithoutRequests(table), seat);

        return struck with
        {
            Game = PoolRules.Strike(table.Game, seat, ball, isBreak),
            Struck = true,
            Seat0 = struck.Seat0 with { Refused = false },
            Seat1 = struck.Seat1 with { Refused = false },
        };
    }

    //@ requires Sane(table) && table.Now < Due(table) && seat in {0, 1}
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Ask(TableState table, int seat, bool toLeave) =>
        WithSeat(table, seat, SeatAt(table, seat) with { Request = After(table.Requests), ToLeave = toLeave }) with { Requests = After(table.Requests) };

    //@ requires Sane(table) && table.Now < Due(table)
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Invite(TableState table, int player) => table with
    {
        Invited = table.Invited.Add(player),
        Barred = table.Barred.Remove(player),
        Told = table.Told.Remove(player),
        Unaware = table.Unaware.Remove(player),
        Invitations = table.Invitations.SetItem(player, table.Invitations.ContainsKey(player) ? table.Invitations[player].Add(table.Host) : ImmutableHashSet<int>.Empty.Add(table.Host)),
    };

    //@ requires Sane(table) && table.Now < Due(table)
    //@ ensures Sane(result) && result.Now == table.Now < Due(result)
    private static TableState Boot(TableState table, int player)
    {
        var there = table.There.Contains(player);
        var barred = table with
        {
            Invited = table.Invited.Remove(player),
            Barred = table.Barred.Add(player),
            Told = there ? table.Told.Add(player) : table.Told,
            Unaware = !there && table.Invited.Contains(player) ? table.Unaware.Add(player) : table.Unaware,
        };
        var off = table.Game.Phase == RulesPhase.Confirming && (table.Seat0.Owner == player || table.Seat1.Owner == player)
            ? End(barred, PoolRules.Cancel(table.Game))
            : barred;

        return there ? TakeOff(WithoutInvitation(off, player), player) : off;
    }

    /// <summary>The game is over: the seats are open again, and whoever had asked to cancel so that they could leave does.</summary>
    //@ requires Sane(table) && game.Phase == RulesPhase.Over
    //@ ensures Sane(result) && result.Now == table.Now < Due(result) && Due(result) == Never
    private static TableState End(TableState table, RulesState game)
    {
        var ended = table with
        {
            Game = game,
            Last0 = table.Seat0.Owner,
            Last1 = table.Seat1.Owner,
            Seat0 = Idle(table.Seat0.Sitter),
            Seat1 = Idle(table.Seat1.Sitter),
        };
        var first = table.Seat0.ToLeave ? TakeOff(ended, table.Seat0.Owner) : ended;

        return table.Seat1.ToLeave ? TakeOff(first, table.Seat1.Owner) : first;
    }

    // ---- small changes ----

    public static Seat Idle(int sitter) => new(sitter, Nobody, NotPressed, false, 0, 0, false, false);

    /// <summary>The game before the first one: over, and won by nobody.</summary>
    public static RulesState NoGame(TableSettings settings) => PoolRules.Cancel(PoolRules.Start(settings.Kind, settings.Training, 0));

    //@ requires seat in {0, 1}
    private static TableState WithSeat(TableState table, int seat, Seat value) => seat == 0 ? table with { Seat0 = value } : table with { Seat1 = value };

    private static TableState WithoutPresses(TableState table) => table with
    {
        Seat0 = table.Seat0 with { Pressed = NotPressed },
        Seat1 = table.Seat1 with { Pressed = NotPressed },
    };

    private static Seat WithoutRequest(Seat seat) => seat with { Request = 0, ToLeave = false };

    private static TableState WithoutRequests(TableState table) => table with { Seat0 = WithoutRequest(table.Seat0), Seat1 = WithoutRequest(table.Seat1) };

    private static TableState WithoutInvitation(TableState table, int player) => table with { Invitations = table.Invitations.Remove(player) };

    //@ requires seat in {0, 1}
    private static TableState NoLongerKept(TableState table, int seat) => WithSeat(table, seat, SeatAt(table, seat) with { Kept = 0 });

    /// <summary>Another turn begins, with its own time.</summary>
    private static TableState NewTurn(TableState table) => table with { Turn = After(table.Turn), Since = table.Now };

    /// <summary>The next number. It starts again at 1 after two thousand million, long after anything with an old one is forgotten.</summary>
    public static int After(int number) => number == int.MaxValue ? 1 : number + 1;

    private static long Earlier(long first, long second) => first < second ? first : second;

    private static bool IsBall(int choice) => choice >= 0 && choice < BallCount;

    private static BallGroup GroupNamed(int choice) =>
        choice == SolidsNamed ? BallGroup.Solids : choice == StripesNamed ? BallGroup.Stripes : BallGroup.None;

    private static TablePrivacy PrivacyNamed(int choice) =>
        choice == 1 ? TablePrivacy.Protected : choice == 2 ? TablePrivacy.Private : TablePrivacy.Public;
}
