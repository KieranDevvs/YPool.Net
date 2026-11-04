using System;
using System.Collections.Generic;
using System.IO;
using YPool.Common.Games;
using YPool.Common.Protocol.Wire;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>
/// Port of <c>server.yutils.YahooTable</c>: a table's watchers, seats, host, invitations and the game, plus the
/// generic table commands (sit, stand, start, chat, boot, …) and rating updates when a game ends.
/// </summary>
public abstract class Table : IGameHandler
{
    private readonly List<ClientSession> _ids = [];
    private readonly HashSet<string> _bootedNames = new(StringComparer.Ordinal);
    private readonly HashSet<string> _invitedNames = new(StringComparer.Ordinal);
    private readonly List<GameHistory> _gameLog = [];
    private bool[] _sitState = [];
    private string? _host;
    private readonly Predicate<ClientSession> _isStale; // cached: RemoveAll(IsStale) allocated a delegate per call
    private int _privacy;
    private int _finishedGameCount = 1;

    protected Table(Room room, int number)
    {
        Room = room;
        Number = number;
        _isStale = IsStale;
        // Java sized this in the constructor, before any properties existed, so it is always 2.
        StartedPlayers = new ClientSession?[GetSitCount()];
    }

    public Room Room { get; }

    public int Number { get; }

    public Dictionary<string, string>? Properties { get; private set; }

    public bool IsFree { get; private set; } = true;

    public IReadOnlyList<ClientSession> Ids => _ids;

    public ClientSession?[] Sits { get; private set; } = [];

    public Game? Game { get; private set; }

    public string? Host => _host;

    public int Privacy => _privacy;

    protected GameHistory? CurrentGameLogEntry { get; private set; }

    protected ClientSession?[] StartedPlayers { get; }

    protected Lobby Lobby => Room.Lobby;

    public abstract int GetGameId();

    public abstract int GetSitCount();

    protected abstract Game CreateGame();

    /// <summary>Called just before a game starts (the pool table remembers who is seated).</summary>
    protected abstract void DoStart();

    public int SeatOf(ClientSession id) => Array.IndexOf(Sits, id);

    public bool IsHost(ClientSession id) => id.Name == _host;

    /// <summary>Sends <paramref name="message"/> to everyone at the table (sending never changes who is at it).</summary>
    protected void BroadcastTable(ReadOnlyMemory<byte> message)
    {
        foreach (var id in _ids)
        {
            id.Send(message);
        }
    }

    protected Message Header(int command) => Message.Table(Number, command);

    // ---- lifecycle ----

    /// <summary>Legacy <c>open</c>: claim this free table, create the game and seat the host as the first watcher.</summary>
    internal bool Open(ClientSession? host, Dictionary<string, string> properties)
    {
        if (!IsFree || host is { IsClosed: true })
        {
            return false;
        }

        try
        {
            Properties = properties;
            _privacy = 0;
            Game = CreateGame();
            Game.Initialize(properties, this, properties.ContainsKey("training") || properties.ContainsKey("automat") ? 1 : 2);
            Game.Setup();
            var count = GetSitCount();
            Sits = new ClientSession?[count];
            _sitState = new bool[count];
            IsFree = false;

            if (host is null)
            {
                return true;
            }

            Room.Broadcast(Room.MakeTableMessage(Number, properties, false));

            JoinId(host);

            return true;
        }
        catch (Exception exception)
        {
            IsFree = true;
            Properties = null;
            Sits = [];
            _sitState = [];
            Game?.Close();
            Game = null;
            Lobby.LogTableError(this, exception);

            return false;
        }
    }

    /// <summary>Legacy <c>release</c>: the last watcher left.</summary>
    internal void Release()
    {
        if (IsFree)
        {
            return;
        }

        IsFree = true;
        _privacy = 0;

        Room.Broadcast(Room.DoneTableMessage(Number));

        _host = null;
        _bootedNames.Clear();
        _invitedNames.Clear();
        CurrentGameLogEntry = null;
        OnReleased();
        Game?.Close();
        Game = null;
        Properties?.Clear();
        _gameLog.Clear();
    }

    protected virtual void OnReleased()
    {
    }

    internal virtual void Close()
    {
        _ids.Clear();
        Sits = [];
        Game?.Close();
        Game = null;
        CurrentGameLogEntry = null;
    }

    private bool IsAtTable(string? name)
    {
        foreach (var session in _ids)
        {
            if (session.Name == name)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsStale(ClientSession id) => id.IsClosed || id.Room != Room || !id.Tables.Contains(this);

    /// <summary>Legacy <c>pruneStaleState</c>: drop watchers and seats whose session left the room.</summary>
    internal void PruneStaleState()
    {
        if (IsFree)
        {
            return;
        }

        _ids.RemoveAll(_isStale);
        // Seats cleared, as bits (there are only a few seats).
        var cleared = 0;

        for (var i = 0; i < Sits.Length; i++)
        {
            if (Sits[i] is { } sit && IsStale(sit))
            {
                Sits[i] = null;
                cleared |= 1 << i;
            }
        }

        if (_ids.Count == 0)
        {
            Release();
            return;
        }

        var nextHost = IsAtTable(_host) ? null : _ids[0].Name;

        for (var seat = 0; seat < Sits.Length; seat++)
        {
            if ((cleared & (1 << seat)) == 0)
            {
                continue;
            }

            BroadcastTable(StandMessage(seat));
            Room.Broadcast(Room.SeatMessage(Number, seat, ""));
        }

        if (nextHost is not null)
        {
            _host = nextHost;
            var change = ChangeHostMessage(_host);
            BroadcastTable(change);
        }
    }

    /// <summary>Legacy <c>joinId</c>: a player starts watching.</summary>
    internal bool JoinId(ClientSession id)
    {
        if (_ids.Count != 0)
        {
            PruneStaleState();
        }

        if (IsFree || id.IsClosed || id.Name is null)
        {
            return false;
        }

        var name = id.Name;

        if (_privacy == 2 && name != _host && !_invitedNames.Contains(name))
        {
            Room.Alert(id, "You cannot join a table you were not invited to.");
            return false;
        }

        if (_bootedNames.Contains(name))
        {
            Room.Alert(id, "You cannot join a table you were booted from!");
            return false;
        }

        if (_ids.Contains(id))
        {
            return false;
        }

        if (Room.CheckFlood(id, id.JoinTableFlood, "join table flood"))
        {
            return false;
        }

        _ids.Add(id);
        id.Tables.Add(this);

        Room.Broadcast(Room.JoinTableMessage(name, Number));

        _invitedNames.Remove(name);
        _host ??= name;

        for (var i = 0; i < Sits.Length; i++)
        {
            if (Sits[i] is { } sit)
            {
                id.Send(SitMessage(i, sit.Avatar, sit.Name!));
            }
        }

        id.Send(ChangeHostMessage(_host));
        DoUpdateGame(id);

        return true;
    }

    /// <summary>Legacy <c>leaveId</c>.</summary>
    internal bool LeaveId(ClientSession id)
    {
        PruneStaleState();

        if (IsFree)
        {
            return false;
        }

        if (!_ids.Contains(id))
        {
            return false;
        }

        DoStand(id);
        _ids.Remove(id);
        id.Tables.Remove(this);

        Room.Broadcast(Room.LeaveTableMessage(id.Name!, Number));

        if (_ids.Count == 0)
        {
            Release();
        }
        else if (IsHost(id))
        {
            _host = _ids[0].Name;
            BroadcastTable(ChangeHostMessage(_host!));
        }

        return true;
    }

    // ---- messages ----

    private byte[] StandMessage(int seat) => Header('d').Byte(seat).ToArray();

    private byte[] ChangeHostMessage(string host) => Header('5').Text(host).ToArray();

    private byte[] SitMessage(int seat, byte avatar, string name) => Header('t').Byte(seat).Byte(avatar).Text(name).ToArray();

    private byte[] SitBeginMessage(int seat) => Header('9').Byte(seat).ToArray();

    protected void TableLog(string message) => BroadcastTable(Header('1').Text(message).ToArray());

    internal void DoChangeAvatar(int seat, byte avatar) => BroadcastTable(Header('8').Byte(seat).Byte(avatar).ToArray());

    /// <summary>Legacy <c>updateGame</c>: the full game state for a new watcher.</summary>
    protected void SendGameState(ClientSession id, Game game)
    {
        var message = Header('a').Data(game).Int(_finishedGameCount);

        if (CurrentGameLogEntry is not null)
        {
            message.Bool(true).Data(CurrentGameLogEntry);
        }
        else
        {
            message.Bool(false);
        }

        id.Send(message.ToArray());
    }

    protected virtual void DoUpdateGame(ClientSession id)
    {
        if (Game is null)
        {
            return;
        }

        SendGameState(id, Game);
        Game.Refresh();
    }

    // ---- commands ----

    /// <summary>Legacy <c>parseData</c>: a table command (<paramref name="command"/> is the signed command byte).</summary>
    internal virtual void ParseData(ClientSession id, int command, WireReader input)
    {
        switch (command)
        {
            case '0': // lost focus
            case '1': // got focus
                var seat = SeatOf(id);

                if (seat >= 0)
                {
                    DoFocus(id, seat, command == '1');
                }

                break;
            case 'A': // robot
                Room.Alert(id, "Bots not allowed for this game.");
                break;
            case 'B': // start game
                DoStartGame(id);
                break;
            case 'C': // chat
                DoChat(id, input.ReadString());
                break;
            case 'D': // stand
                DoStand(id);
                break;
            case 'Q': // boot
                DoBoot(id, input.ReadString());
                break;
            case 'T': // sit
                DoSit(id, input.ReadByte());
                break;
            case 'X': // cancel response
                var accept = input.ReadBoolean();
                var save = input.ReadBoolean();

                if (SeatOf(id) >= 0)
                {
                    DoCancelResponse(id, accept, save, id.Name!);
                }

                break;
            case '^': // invite
                DoInvite(id, input.ReadString());
                break;
            case '{': // resign
                DoResign(input.ReadByte());
                break;
            case '%': // privacy
                DoChangeTablePrivacy(id, input.ReadByte());
                break;
            case '(': // "notify empty time per move": ignored
                break;
            case '!': // cancel request
                var saveRequest = input.ReadBoolean();
                var requester = SeatOf(id);

                if (requester >= 0)
                {
                    DoCancelRequest(id, requester, saveRequest);
                }

                break;
            default:
                throw new InvalidDataException($"Illegal table command: {command} ({(char)(command & 0xff)})");
        }
    }

    private void DoFocus(ClientSession id, int seat, bool focused)
    {
        if (Room.CheckFlood(id, id.FocusFlood, "focus flood"))
        {
            return;
        }

        BroadcastTable(Header('2').Byte(seat).Bool(focused).ToArray());
    }

    private bool DoChat(ClientSession id, string message)
    {
        if (id.Ban is { Type: BanType.Mute })
        {
            return false;
        }

        if (Room.CheckFlood(id, id.TableChatFlood, "table chat flood", mute: true))
        {
            return false;
        }

        var name = id.Name!;
        var packet = Header('c').Text(name).Text(message).ToArray();

        foreach (var other in _ids)
        {
            if (!other.IsIgnored(name))
            {
                other.Send(packet);
            }
        }

        return true;
    }

    private bool DoBoot(ClientSession id, string name)
    {
        if (!IsHost(id))
        {
            Room.Alert(id, "You are not the host of table");
            return false;
        }

        if (Properties is not null && Game.IsRated(Properties) && Game is { Running: true })
        {
            Room.Alert(id, "You cannot boot players from a rated game in progress.");
            return false;
        }

        _bootedNames.Add(name);
        TableLog($"{name} was booted from the table by {id.Name}");
        Room.DoBoot(id, Number, name);

        return true;
    }

    /// <summary>Legacy <c>doSit</c>. (Java's bounds check let the seat count through and then failed.)</summary>
    internal bool DoSit(ClientSession id, int seat)
    {
        if (seat < 0 || seat >= Sits.Length)
        {
            return false;
        }

        var name = id.Name!;

        if (_privacy != 0 && name != _host && !_invitedNames.Contains(name))
        {
            return false;
        }

        if (SeatOf(id) >= 0)
        {
            return false;
        }

        if (Sits[seat] is not null)
        {
            return false;
        }

        if (Room.CheckFlood(id, id.SitFlood, "sit flood"))
        {
            return false;
        }

        Sits[seat] = id;
        RefreshStartedPlayerReference(id);

        Room.Broadcast(Room.SeatMessage(Number, seat, name));

        BroadcastTable(SitMessage(seat, id.Avatar, name));

        return true;
    }

    internal bool DoStand(ClientSession id)
    {
        var seat = SeatOf(id);

        if (seat < 0)
        {
            return false;
        }

        Sits[seat] = null;
        BroadcastTable(StandMessage(seat));

        Room.Broadcast(Room.SeatMessage(Number, seat, ""));

        return true;
    }

    private bool DoStartGame(ClientSession id)
    {
        if (Room.CheckFlood(id, id.StartFlood, "start flood"))
        {
            return false;
        }

        var game = Game;

        if (game is null || game.Running)
        {
            return false;
        }

        var allSeated = true;
        var allReady = true;
        var mySeat = -1;

        for (var i = 0; i < Sits.Length; i++)
        {
            if (Sits[i] is null || !ReferenceEquals(Sits[i], id))
            {
                allSeated &= Sits[i] is not null;
                allReady &= _sitState[i];

                continue;
            }

            _sitState[i] = true;
            mySeat = i;
            BroadcastTable(SitBeginMessage(mySeat));
        }

        if (allSeated && mySeat != -1)
        {
            if (allReady || !Game.IsRated(Properties!))
            {
                DoStart();
                game.SetRunning(true);
                Array.Clear(_sitState);
                var begin = Header('b').ToArray();
                var noneReady = SitBeginMessage(-1);

                foreach (var other in _ids)
                {
                    other.Send(begin);
                    other.Send(noneReady);
                }

                return true;
            }

            return false;
        }

        BroadcastTable(SitBeginMessage(-1));

        return false;
    }

    private void DoCancelRequest(ClientSession id, int seat, bool save)
    {
        if (Room.CheckFlood(id, id.CancelRequestFlood, "cancel request flood"))
        {
            return;
        }

        if (Game is not { Running: true })
        {
            return;
        }

        BroadcastTable(Header('=').Byte(seat).Bool(save).ToArray());
    }

    private void DoCancelResponse(ClientSession id, bool accept, bool save, string name)
    {
        if (Room.CheckFlood(id, id.CancelResponseFlood, "cancel response flood"))
        {
            return;
        }

        if (Game is not { Running: true })
        {
            return;
        }

        // Java never implemented refusing a cancel request.
        if (accept)
        {
            BroadcastTable(Header('x').Bool(save).Text(name).ToArray());
        }
    }

    private bool DoInvite(ClientSession id, string name)
    {
        if (!IsHost(id))
        {
            Room.Alert(id, "You are not the host");
            return false;
        }

        if (!Room.DoInvite(id, name, Number))
        {
            return false;
        }

        _invitedNames.Add(name);
        _bootedNames.Remove(name);

        return true;
    }

    private bool DoResign(int seat)
    {
        var game = Game;

        if (game is not { Running: true })
        {
            return false;
        }

        game.DoResign(seat);
        BroadcastTable(Header('[').Byte(seat).ToArray());

        return true;
    }

    private bool DoChangeTablePrivacy(ClientSession id, int privacy)
    {
        if (!IsHost(id))
        {
            Room.Alert(id, "You are not the host");
            return false;
        }

        if (Room.CheckFlood(id, id.ChangeTablePrivacyFlood, "change table privacy flood"))
        {
            return false;
        }

        _privacy = privacy;
        Room.DoChangeTablePrivacy(Number, privacy);

        return true;
    }

    // ---- IGameHandler ----

    public virtual void HandleStart()
    {
        var players = new string?[StartedPlayers.Length];

        for (var i = 0; i < players.Length; i++)
        {
            players[i] = GetStartedOrCurrentSeatPlayer(i)?.Name;
        }

        CurrentGameLogEntry = new GameHistory(Lobby.NowMilliseconds, players, 1L << GetGameId());
    }

    public virtual void HandleStartTick(int time)
    {
    }

    /// <summary>Legacy <c>handleStop</c>: a game ended; for rated games, update ratings and record it.</summary>
    public virtual void HandleStop(IWireSerializable? data)
    {
        _finishedGameCount++;
        var wonTurn = GetWonTurn(data);
        var entry = CurrentGameLogEntry;

        if (entry is null)
        {
            return;
        }

        entry.Result = wonTurn;

        if (Properties is null || !Game.IsRated(Properties) || wonTurn is null)
        {
            return;
        }

        if (Lobby.NowMilliseconds - entry.TimeMilliseconds < MinimumRatedGameDurationMilliseconds)
        {
            TableLog("This game was too short for rating");
            return;
        }

        var players = new ClientSession?[StartedPlayers.Length];
        var oldRating = new int[StartedPlayers.Length];

        for (var i = 0; i < StartedPlayers.Length; i++)
        {
            players[i] = ResolveStartedPlayer(i);
            oldRating[i] = players[i]?.RealRating ?? Ratings.Provisional;
        }

        var newRating = Ratings.Compute(oldRating, wonTurn);

        for (var i = 0; i < StartedPlayers.Length; i++)
        {
            var player = players[i];
            var outcome = wonTurn[i] == (int)SeatResult.Won ? GameOutcome.Win : wonTurn[i] == (int)SeatResult.Lost ? GameOutcome.Loss : GameOutcome.Draw;
            player?.Profile?.RecordResult(outcome, newRating[i]);
            var delta = newRating[i] - oldRating[i];
            entry.OldRatings[i] = oldRating[i];
            entry.NewRatings[i] = newRating[i];
            var playerName = player?.Name ?? GetStartedPlayerName(i);
            TableLog($"{playerName} has old rating {oldRating[i]} and now have the new rating {newRating[i]}"
                + $"{(delta != 0 ? $" ({(delta > 0 ? $"+{delta}" : delta.ToString(System.Globalization.CultureInfo.InvariantCulture))})" : "")}");
        }

        Lobby.Database.InsertGame(new PoolGameRecord
        {
            PlayedAt = DateTimeOffset.FromUnixTimeMilliseconds(entry.TimeMilliseconds).UtcDateTime,
            Players = Blob(writer =>
            {
                writer.WriteShort(entry.Players.Length);

                foreach (var seatName in entry.Players)
                {
                    writer.WriteString(seatName ?? "");
                }
            }),
            OldRatings = Blob(writer =>
            {
                writer.WriteShort(entry.OldRatings.Length);

                foreach (var rating in entry.OldRatings)
                {
                    writer.WriteInt(rating);
                }
            }),
            NewRatings = Blob(writer =>
            {
                writer.WriteShort(entry.NewRatings.Length);

                foreach (var rating in entry.NewRatings)
                {
                    writer.WriteInt(rating);
                }
            }),
            GameData = null,
            Flags = entry.Flags,
            Result = wonTurn.Length == 0 ? null : Blob(writer =>
            {
                foreach (var turnResult in wonTurn)
                {
                    writer.WriteInt(turnResult);
                }
            }),
        });
        _gameLog.Add(entry);
    }

    public virtual void HandleStopTick()
    {
    }

    public virtual void HandleUpdateStatus(bool allSeatsStarted)
    {
    }

    /// <summary>Pool rated games had no minimum length (other Java games required 30 s).</summary>
    protected virtual long MinimumRatedGameDurationMilliseconds => 30_000;

    private static byte[] Blob(Action<WireWriter> write)
    {
        var writer = new WireWriter();
        write(writer);

        return writer.ToArray();
    }

    private int[]? GetWonTurn(IWireSerializable? data)
    {
        if (data is not ByteArrayData bytes)
        {
            return null;
        }

        var result = new int[GetSitCount()];

        for (var i = 0; i < result.Length; i++)
        {
            result[i] = bytes.ByteAt(i);
        }

        return result;
    }

    private string GetStartedPlayerName(int index)
    {
        if (CurrentGameLogEntry?.Players is { } players && index < players.Length && !string.IsNullOrEmpty(players[index]))
        {
            return players[index]!;
        }

        return GetStartedOrCurrentSeatPlayer(index)?.Name ?? "Unknown";
    }

    private ClientSession? GetCurrentSeatPlayer(int index) =>
        index >= 0 && index < Sits.Length && Sits[index] is { Profile: not null } session ? session : null;

    private ClientSession? GetStartedOrCurrentSeatPlayer(int index) =>
        index >= 0 && index < StartedPlayers.Length && StartedPlayers[index] is { Name: not null } session ? session : GetCurrentSeatPlayer(index);

    private void RefreshStartedPlayerReference(ClientSession id)
    {
        if (CurrentGameLogEntry?.Players is not { } players || id.Name is not { } joined)
        {
            return;
        }

        for (var i = 0; i < StartedPlayers.Length && i < players.Length; i++)
        {
            if (joined == players[i])
            {
                StartedPlayers[i] = id;
            }
        }
    }

    private ClientSession? ResolveStartedPlayer(int index)
    {
        if (index >= 0 && index < StartedPlayers.Length && StartedPlayers[index] is { Profile: not null } started)
        {
            return started;
        }

        var name = GetStartedPlayerName(index);

        if (name != "Unknown" && Room.GetId(name) is { Profile: not null } inRoom)
        {
            return inRoom;
        }

        return GetCurrentSeatPlayer(index);
    }

    public override string ToString() => $"{Room.Yport}#{Number}";
}
