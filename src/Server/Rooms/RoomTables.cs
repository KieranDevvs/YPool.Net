using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>
/// The tables of a room. What happens at them is the proved rules' doing (<see cref="TablePlay"/>, <see cref="RoomRules"/>;
/// docs/physics-verification-plan.md). This passes on what players ask, lets the time go by, and after every change sends each
/// player what the rules say they may know (<see cref="Screens"/>).
/// </summary>
public sealed class RoomTables
{
    /// <summary>Before the table itself: the message's id and the table's number.</summary>
    private const int HeaderLength = 2;

    /// <summary>
    /// The most names a host can keep away from a table without their ever having been here. (Whoever is here can always be booted.)
    /// </summary>
    private const int MostStrangersBarred = 1000;

    /// <summary>The most results that are kept for one player who hasn't heard them: more than anybody misses.</summary>
    private const int MostResultsKept = 50;

    /// <summary>For so many days a result waits for a player to come back.</summary>
    private const int DaysKept = 30;

    private const long Day = 24 * 60 * 60 * 1000;

    /// <summary>With fewer names than this, it isn't worth looking for those that nobody needs any more.</summary>
    private const int FewNames = 1000;

    private readonly Room _room;
    private readonly PlayerNumbers _players = new();
    private readonly PoolTable?[] _tables = new PoolTable?[RoomRules.TableCount + 1];
    private RoomState _state = RoomRules.Open();
    private long _resultsTold;

    // How many results there were at the end of each of the last days, and when the next one ends.
    private readonly Queue<long> _resultsByDay = [];
    private long _dayEnds = Day;

    // With so many names, those that nobody needs are forgotten.
    private int _tooManyNames = FewNames;
    private ContactLog _log;

    internal RoomTables(Room room)
    {
        _room = room;
    }

    /// <summary>The room as the rules have it.</summary>
    public RoomState State => _state;

    /// <summary>How many tables are open.</summary>
    public int Count => _state.Tables.Count;

    /// <summary>An open table, or null.</summary>
    public PoolTable? this[int number] => number >= 0 && number < _tables.Length ? _tables[number] : null;

    private Lobby Lobby => _room.Lobby;

    /// <summary>The number the rules know a player by.</summary>
    public int NumberOf(string name) => _players.Of(name);

    public string NameOf(int player) => _players.NameOf(player);

    /// <summary>How many players have a number.</summary>
    internal int NamesKnown => _players.Count - 1;

    /// <summary>The state of an open table.</summary>
    public TableState StateOf(int number) => _state.Tables[number];

    /// <summary>
    /// For tests: the game on a table goes on from <paramref name="game"/>, with the balls named in <paramref name="places"/> put there, and
    /// everyone is told.
    /// </summary>
    internal void Arrange(int number, RulesState game, params (int Ball, Vec Place)[] places)
    {
        var table = this[number]!;
        var balls = table.Balls.Balls;

        foreach (var (ball, place) in places)
        {
            balls[ball] = balls[ball] with { Place = place };
        }

        table.Change(table.Balls with { Balls = balls }, struck: false);
        var before = StateOf(number);
        _state = _state with { Tables = _state.Tables.SetItem(number, before with { Game = game }) };
        Publish(table, before, new BallsChange(BallsNews.Now, 0, default));
    }

    // ---- what players ask ----

    /// <summary>Opens a table for <paramref name="id"/>, who is its host. Gives its number, or 0 if none is free.</summary>
    internal int Open(ClientSession id, TableSettings settings, string description)
    {
        var number = RoomRules.FreeTable(_state);

        if (number != 0)
        {
            _state = RoomRules.OpenTable(_state, settings, NumberOf(id.Name!), Lobby.ElapsedMilliseconds);
            OnOpened(number, description);
        }

        return number;
    }

    /// <summary>Brings a player to the first table they may come to, or opens one. Gives false if there is none.</summary>
    internal bool PlayNow(ClientSession id)
    {
        var player = NumberOf(id.Name!);
        var number = RoomRules.TableFor(_state, player, Lobby.ElapsedMilliseconds);

        if (number == 0)
        {
            return Open(id, RoomRules.PlayNowSettings(), "") != 0;
        }

        Do(number, new TableCommand(TableCommandKind.Come, player, StateOf(number).Opening, 0, 0, 0, 0, false), default, "");

        return true;
    }

    /// <summary>Brings a player to the first table that <paramref name="name"/> is at. Gives false if they aren't at any.</summary>
    internal bool Watch(ClientSession id, string name)
    {
        var target = _players.Find(name);

        foreach (var (number, state) in _state.Tables.OrderBy(table => table.Key))
        {
            if (state.There.Contains(target))
            {
                Do(id, new ClientMessage.Ask(number, TableCommandKind.Come, state.Opening, 0, 0, "", 0, false));

                return true;
            }
        }

        return false;
    }

    /// <summary>What a player asks of a table. If it is refused, they are told.</summary>
    internal void Do(ClientSession id, ClientMessage.Ask ask)
    {
        var command = new TableCommand(ask.Kind, NumberOf(id.Name!), ask.Opening, ask.Game, ask.Turn, OtherOf(ask), ask.Choice, ask.ToLeave);

        // The rules keep who was booted by number, and a name that no player can have has none.
        var why = ask.Kind == TableCommandKind.Boot && command.Other == PlayerNumbers.Unknown && this[ask.Table] is not null
            ? Refusal.NotReached
            : Do(ask.Table, command, ask.Aim, Room.Cut(ask.Reason));

        if (why == Refusal.None || id.IsClosed)
        {
            return;
        }

        using var refused = ServerMessage.Create(ServerMessageId.Refused, ask.Table).Byte((int)ask.Kind).Byte((int)why).Text(ask.Other);
        id.Send(refused);

        // Their screen may have gone ahead: it gets the table as it is.
        if ((Screens.IsMove(ask.Kind) || ask.Kind == TableCommandKind.Rerack) && this[ask.Table] is { } table && StateOf(ask.Table).There.Contains(command.Player))
        {
            TellInside(table, StateOf(ask.Table), id, new BallsChange(BallsNews.Now, 0, default));
        }
    }

    /// <summary>
    /// The player a request is about. The host may boot somebody who has never been here, by name, so that they can't come: they
    /// get their number now, if a player can have that name at all, and there aren't too many of them already.
    /// </summary>
    private int OtherOf(ClientMessage.Ask ask)
    {
        var known = _players.Find(ask.Other);

        if (ask.Kind != TableCommandKind.Boot || !_state.Tables.TryGetValue(ask.Table, out var table) || _room.GetId(ask.Other) is not null
            || PlayersOf(table).Contains(known))
        {
            return known;
        }

        return AccountService.IsValidName(ask.Other) && table.Barred.Count < MostStrangersBarred ? NumberOf(ask.Other) : PlayerNumbers.Unknown;
    }

    private Refusal Do(int number, TableCommand command, Aim aim, string reason)
    {
        var now = Lobby.ElapsedMilliseconds;
        BringUpToDate(number, now);

        if (this[number] is not { } table)
        {
            return Refusal.Closed;
        }

        var before = StateOf(number);
        var racks = command.Kind is TableCommandKind.Start or TableCommandKind.Rerack;
        var outside = new TableFacts(false, false, command.Kind == TableCommandKind.Invite && Reaches(command), racks ? Lobby.Draw(2) : 0);
        var (room, balls, why) = TablePlay.Do(_state, table.Balls, number, command, aim, outside, racks ? RackDraws.From(Lobby.Draw) : RackDraws.None, now);
        _state = room;

        if (why == Refusal.None)
        {
            table.Change(balls, command.Kind == TableCommandKind.Strike);
            Publish(table, before, new BallsChange(NewsOf(before, command.Kind, number), command.Choice, aim));
            Notify(number, before, command, reason);
        }
        else if (why == Refusal.Barred)
        {
            // A player turned away knows from then on that they were booted.
            Publish(table, before, default);
        }

        return why;
    }

    /// <summary>What a command did to the balls.</summary>
    private BallsNews NewsOf(TableState before, TableCommandKind kind, int number)
    {
        if (kind == TableCommandKind.Strike)
        {
            return BallsNews.Struck;
        }

        // Put down, racked again, racked for a game that both have confirmed, or stopped as the game ended.
        return kind is TableCommandKind.PlaceBall or TableCommandKind.Rerack
            || (_state.Tables.TryGetValue(number, out var after) && TableRules.IsConfirmed(after) && !TableRules.IsConfirmed(before))
            || (before.Game.Phase == RulesPhase.Moving && after.Game.Phase != RulesPhase.Moving)
            ? BallsNews.Now
            : BallsNews.None;
    }

    /// <summary>An invitation can reach the player: they are in the room, take invitations and don't ignore the host.</summary>
    private bool Reaches(TableCommand command) =>
        _room.GetId(NameOf(command.Other)) is { DeclineAllInvitations: false } target && !target.IsIgnored(NameOf(command.Player));

    /// <summary>A player leaves the room, or has lost the connection to it.</summary>
    internal void LeaveRoom(ClientSession id)
    {
        var player = NumberOf(id.Name!);

        for (var number = 1; number < _tables.Length; number++)
        {
            if (this[number] is not { } table)
            {
                continue;
            }

            table.Tell(player, null);
            var state = StateOf(number);

            if (state.There.Contains(player) || state.Invitations.ContainsKey(player))
            {
                Do(number, new TableCommand(TableCommandKind.LeaveRoom, player, state.Opening, 0, 0, 0, 0, false), default, "");
            }
        }
    }

    /// <summary>How the shooter's cue lies now, for everybody else at the table.</summary>
    internal void ShowCue(ClientSession id, int number, CueView view)
    {
        if (this[number] is not { } table || !IsShooter(id, StateOf(number)) || Controls.Heard(table.Cue, view) == table.Cue || !IsPossible(table, view))
        {
            return;
        }

        table.Cue = view;
        using var message = CueMessage(table);

        foreach (var other in Inside(number))
        {
            if (!ReferenceEquals(other, id))
            {
                other.Send(message);
            }
        }
    }

    /// <summary>
    /// Whether the controls can make such a cue: on a ball its player may strike (or on none), as long as cues are, pulled back no
    /// further than it goes, and with the mark on the spin ball. The screens rely on it, and so does the next shot's cue.
    /// </summary>
    private static bool IsPossible(PoolTable table, CueView view)
    {
        const long least = 149L << 16;
        const long most = 151L << 16;
        var length = (long)view.Cue.X * view.Cue.X + (long)view.Cue.Y * view.Cue.Y;
        var isOnABall = view.Ball == PoolRules.CueBall || (table.Settings.Training && view.Ball > PoolRules.CueBall && view.Ball < Table.Count);

        return (view.Ball == Controls.NoBall || (isOnABall && Table.IsInPlay(table.Balls.Balls[view.Ball])))
            && length is >= least * least and <= most * most
            && view.Pull is >= 0 and <= Aiming.FullPull
            && view.Mark.X is >= -Controls.Reach and <= Controls.Reach && view.Mark.Y is >= -Controls.Reach and <= Controls.Reach
            && view.Mark.X * view.Mark.X + view.Mark.Y * view.Mark.Y <= Controls.Reach * Controls.Reach;
    }

    private bool IsShooter(ClientSession id, TableState state) =>
        TableRules.SeatOf(state, NumberOf(id.Name!)) is >= 0 and var seat && PoolRules.MayMove(state.Game, seat, RulesPhase.Aiming);

    /// <summary>A player who sits at the table looks at it, or away: everybody there sees which.</summary>
    internal void ShowFocus(ClientSession id, int number, bool focused)
    {
        if (this[number] is null || TableRules.SeatOf(StateOf(number), NumberOf(id.Name!)) is not (>= 0 and var seat))
        {
            return;
        }

        using var message = ServerMessage.Create(ServerMessageId.Focus, number).Byte(seat).Bool(focused);

        foreach (var other in Inside(number))
        {
            other.Send(message);
        }
    }

    /// <summary>A player says something at a table they are at.</summary>
    internal void Say(ClientSession id, int number, string text)
    {
        if (this[number] is null || !StateOf(number).There.Contains(NumberOf(id.Name!)))
        {
            return;
        }

        using var message = ServerMessage.Create(ServerMessageId.TableChat, number).Text(id.Name!).Text(text);

        foreach (var other in Inside(number))
        {
            if (!other.IsIgnored(id.Name!))
            {
                other.Send(message);
            }
        }
    }

    /// <summary>A line in the chat of everybody at a table.</summary>
    private void Log(int number, string text)
    {
        using var message = ServerMessage.Create(ServerMessageId.TableLog, number).Text(text);

        foreach (var id in Inside(number))
        {
            id.Send(message);
        }
    }

    /// <summary>Everybody who is at an open table.</summary>
    private IEnumerable<ClientSession> Inside(int number)
    {
        foreach (var player in StateOf(number).There)
        {
            if (_room.GetId(NameOf(player)) is { } id)
            {
                yield return id;
            }
        }
    }

    // ---- time ----

    /// <summary>15 ms have gone by.</summary>
    internal void Tick()
    {
        var now = Lobby.ElapsedMilliseconds;
        ForgetOldResults(now);
        ForgetNames();

        for (var number = 1; number < _tables.Length; number++)
        {
            if (_tables[number] is null)
            {
                continue;
            }

            try
            {
                Tick(number, now);
            }
            catch (Exception exception)
            {
                // The proofs say that this can't happen. If it does, the other tables go on.
                Lobby.LogTableError(_room, number, exception);
                _state = _state with { Tables = _state.Tables.Remove(number) };
                Close(number);
            }
        }
    }

    private void Tick(int number, long now)
    {
        BringUpToDate(number, now);

        if (this[number] is not { } table)
        {
            return;
        }

        var before = StateOf(number);

        if (before.Game.Phase == RulesPhase.Moving)
        {
            var balls = table.Balls;
            var logged = 0;
            var goesOn = TablePlay.Tick(ref _state, ref balls, number, ref _log, ref logged, now);
            table.Change(balls, false);

            if (!goesOn)
            {
                Publish(table, before, new BallsChange(BallsNews.Stopped, 0, default));
            }
        }

        table.TickRail();
    }

    /// <summary>
    /// Everything that was due at a table by now happens: a turn runs out, a start wasn't confirmed, a deserted game is given up. The
    /// balls go with the news, as a strike that came too late has been played on the shooter's screen.
    /// </summary>
    private void BringUpToDate(int number, long now)
    {
        if (this[number] is { } table && TableRules.Due(StateOf(number)) <= now)
        {
            var before = StateOf(number);
            _state = RoomRules.Advance(_state, number, now);
            Publish(table, before, new BallsChange(BallsNews.Now, 0, default));
        }
    }

    // ---- what players are told ----

    private void OnOpened(int number, string description)
    {
        var table = new PoolTable(number, StateOf(number).Settings, description);
        _tables[number] = table;

        using (var opened = ServerMessage.Create(ServerMessageId.TableOpened))
        {
            WriteOpened(opened, table);
            _room.Broadcast(opened);
        }

        TellEveryone(table, StateOf(number), [], default);
    }

    /// <summary>What a table is, once and for all: its number, its opening, its settings and what its maker says of it.</summary>
    private void WriteOpened(ServerMessage message, PoolTable table)
    {
        message.Byte(table.Number).Int(StateOf(table.Number).Opening);
        TableWire.WriteSettings(message.Writer, table.Settings);
        message.Text(table.Description);
    }

    /// <summary>All the tables, for a player who comes into the room.</summary>
    internal void WriteSnapshot(ServerMessage message, ClientSession id)
    {
        var player = NumberOf(id.Name!);
        message.Count(Count);

        foreach (var number in _state.Tables.Keys.Order())
        {
            var table = _tables[number]!;
            WriteOpened(message, table);
            using var seen = OutsideMessage(table, StateOf(number), player);
            message.Bytes(seen.Span[HeaderLength..]);
            table.Tell(player, seen.Span.ToArray());
        }
    }

    private void Close(int number)
    {
        _tables[number] = null;
        using var closed = ServerMessage.Create(ServerMessageId.TableClosed, number);
        _room.Broadcast(closed);
    }

    /// <summary>A table has changed from <paramref name="before"/> to what it is now: everyone is told what they may know of it.</summary>
    private void Publish(PoolTable table, TableState before, BallsChange change)
    {
        if (!_state.Tables.TryGetValue(table.Number, out var after))
        {
            Close(table.Number);
        }
        else
        {
            if (after.GameNumber != before.GameNumber)
            {
                table.Started = Lobby.Now;
            }

            if (after.Turn != before.Turn)
            {
                LayCue(table, after);
            }

            TellEveryone(table, after, before.There, change);
        }

        TellResults(table);
    }

    /// <summary>A shot begins with the cue laid as every screen lays it, until the shooter moves it.</summary>
    private static void LayCue(PoolTable table, TableState state)
    {
        var balls = table.Balls;
        var lineup = Controls.LineupOf(state, TableRules.Nobody, 0, balls.Balls, balls.Racked) with { Shot = state.Turn };
        table.Cue = Controls.FirstView(lineup, balls.Balls, table.Cue.Ball);
    }

    private void TellEveryone(PoolTable table, TableState state, ImmutableArray<int> before, BallsChange change)
    {
        byte[]? shared = null;

        foreach (var id in _room.Ids)
        {
            var player = NumberOf(id.Name!);

            if (!state.There.Contains(player))
            {
                TellOutside(table, state, id, player, ref shared);
            }
            else if (before.Contains(player))
            {
                TellInside(table, state, id, change);
            }
            else
            {
                table.Tell(player, null);
                TellInside(table, state, id, new BallsChange(BallsNews.Now, 0, default));
                using var cue = CueMessage(table);
                id.Send(cue);
            }
        }
    }

    /// <summary>Someone who isn't there hears of what they can see from the room, and only when that has changed.</summary>
    private void TellOutside(PoolTable table, TableState state, ClientSession id, int player, ref byte[]? shared)
    {
        byte[] news;

        if (state.Invited.Contains(player) || state.Unaware.Contains(player) || state.Told.Contains(player) || state.Invitations.ContainsKey(player))
        {
            using var own = OutsideMessage(table, state, player);
            news = own.Span.ToArray();
        }
        else
        {
            if (shared is null)
            {
                using var same = OutsideMessage(table, state, player);
                shared = same.Span.ToArray();
            }

            news = shared;
        }

        if (table.Told(player) is not { } told || !told.AsSpan().SequenceEqual(news))
        {
            table.Tell(player, news);
            id.Send(news);
        }
    }

    private ServerMessage OutsideMessage(PoolTable table, TableState state, int player)
    {
        var message = ServerMessage.Create(ServerMessageId.Table, table.Number);
        TableWire.WriteTable(message.Writer, Screens.Seen(state, player), player, _players);

        return message;
    }

    private void TellInside(PoolTable table, TableState state, ClientSession id, BallsChange change)
    {
        var player = NumberOf(id.Name!);
        using var message = ServerMessage.Create(ServerMessageId.Table, table.Number);
        TableWire.WriteTable(message.Writer, Screens.Seen(state, player), player, _players);
        message.Byte((int)change.News);

        switch (change.News)
        {
            case BallsNews.Struck:
                message.Byte(change.Ball);
                TableWire.WriteVec(message.Writer, change.Aim.Tip);
                TableWire.WriteVec(message.Writer, change.Aim.Offset);
                message.Byte(change.Aim.Hint);
                break;
            case BallsNews.Stopped or BallsNews.Now:
                table.WriteBalls(message.Writer, state);
                break;
        }

        id.Send(message);
    }

    private static ServerMessage CueMessage(PoolTable table)
    {
        var message = ServerMessage.Create(ServerMessageId.Cue, table.Number);
        TableWire.WriteCue(message.Writer, table.Cue);

        return message;
    }

    /// <summary>Those whom a command concerns are told of it: an invitation, a no to one, a boot, a no to a request to cancel.</summary>
    private void Notify(int number, TableState before, TableCommand command, string reason)
    {
        if (command.Kind == TableCommandKind.Boot && this[number] is not null)
        {
            Log(number, $"{NameOf(command.Other)} was booted from the table by {NameOf(command.Player)}");
        }

        if (command.Kind is not (TableCommandKind.Invite or TableCommandKind.Decline or TableCommandKind.Boot or TableCommandKind.Refuse))
        {
            return;
        }

        foreach (var id in _room.Ids)
        {
            var notice = Screens.Told(before, command, NumberOf(id.Name!));

            if (notice != Notice.None)
            {
                using var message = ServerMessage.Create(ServerMessageId.Notice, number).Byte((int)notice).Text(NameOf(command.Player)).Text(reason);
                id.Send(message);
            }
        }
    }

    // ---- results ----

    /// <summary>The games at a table that have ended since the last time: the rated ones are recorded, and everyone they concern is told.</summary>
    private void TellResults(PoolTable table)
    {
        if (_resultsTold == _state.Results)
        {
            return;
        }

        while (_resultsTold < _state.Results)
        {
            _resultsTold++;
            var (result, who) = _state.News[_resultsTold];

            using (var message = ResultMessage(_resultsTold, result))
            {
                foreach (var player in who)
                {
                    _room.GetId(NameOf(player))?.Send(message);
                }
            }

            if (result.Rated)
            {
                Record(table, result);
            }
        }

        ForgetTooManyResults();
    }

    private void Record(PoolTable table, Result result) => Lobby.RecordGame(
        new RatedGame(table.Settings.Kind, table.Started, NameOf(result.Player0), NameOf(result.Player1), result.Winner),
        line =>
        {
            // The table may have closed by then.
            if (this[table.Number] == table)
            {
                Log(table.Number, line);
            }
        });

    /// <summary>A player has come into the room: they are told of the games that ended without their hearing how.</summary>
    internal void TellMissedResults(ClientSession id)
    {
        var player = NumberOf(id.Name!);

        foreach (var (number, news) in _state.News.Where(news => news.Value.Who.Contains(player)).OrderBy(news => news.Key))
        {
            using var message = ResultMessage(number, news.Result);
            id.Send(message);
        }
    }

    /// <summary>A client that never says it has a result doesn't get them all kept for it: only the newest.</summary>
    private void ForgetTooManyResults()
    {
        if (_state.News.Count <= MostResultsKept)
        {
            return;
        }

        var kept = new Dictionary<int, int>();

        foreach (var (number, news) in _state.News.OrderByDescending(news => news.Key))
        {
            foreach (var player in news.Who)
            {
                var newer = kept.GetValueOrDefault(player);
                kept[player] = newer + 1;

                if (newer >= MostResultsKept)
                {
                    _state = RoomRules.Heard(_state, number, player);
                }
            }
        }
    }

    /// <summary>Once a day, the results that nobody has come back for since <see cref="DaysKept"/> days ago count as heard.</summary>
    private void ForgetOldResults(long now)
    {
        if (now < _dayEnds)
        {
            return;
        }

        _dayEnds += Day;
        _resultsByDay.Enqueue(_state.Results);

        if (_resultsByDay.Count <= DaysKept)
        {
            return;
        }

        var last = _resultsByDay.Dequeue();

        foreach (var (number, news) in _state.News.Where(news => news.Key <= last))
        {
            foreach (var player in news.Who)
            {
                _state = RoomRules.Heard(_state, number, player);
            }
        }
    }

    /// <summary>
    /// When there are many names, those that nothing goes by any more are forgotten: players who have left, and those who were booted from
    /// tables that have closed since. That is looked into each time there are twice as many as were needed the last time.
    /// </summary>
    private void ForgetNames()
    {
        if (_players.Count <= _tooManyNames)
        {
            return;
        }

        var needed = new HashSet<int>(_room.Ids.Select(id => NumberOf(id.Name!)));

        foreach (var table in _state.Tables.Values)
        {
            needed.UnionWith(PlayersOf(table));
        }

        foreach (var (result, who) in _state.News.Values)
        {
            needed.UnionWith([result.Player0, result.Player1, .. who]);
        }

        _players.KeepOnly(needed);
        _tooManyNames = Math.Max(FewNames, 2 * _players.Count);
    }

    /// <summary>Every player that a table's state speaks of.</summary>
    internal static IEnumerable<int> PlayersOf(TableState table) =>
    [
        table.Host, .. table.There, .. table.Invited, .. table.Barred, .. table.Told, .. table.Unaware,
        .. table.Invitations.Keys, .. table.Invitations.Values.SelectMany(hosts => hosts),
        table.Seat0.Sitter, table.Seat0.Owner, table.Seat1.Sitter, table.Seat1.Owner, table.Last0, table.Last1,
    ];

    /// <summary>A result has reached the player.</summary>
    internal void Heard(ClientSession id, long number) => _state = RoomRules.Heard(_state, number, NumberOf(id.Name!));

    private ServerMessage ResultMessage(long number, Result result) => ServerMessage.Create(ServerMessageId.GameResult)
        .Long(number).Byte(result.Table).Int(result.Opening).Int(result.Game)
        .Text(NameOf(result.Player0)).Text(NameOf(result.Player1)).Byte(result.Winner).Bool(result.Rated);

    /// <summary>What a change did to the balls: for a strike, the ball and the aim.</summary>
    private readonly record struct BallsChange(BallsNews News, int Ball, Aim Aim);
}
