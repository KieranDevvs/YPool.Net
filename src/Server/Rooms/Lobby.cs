using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using YPool.Common.Pool;
using YPool.Common.Protocol.Messages;
using YPool.Data;
using YPool.Server.Persistence;

namespace YPool.Server.Rooms;

/// <summary>
/// The game server: the rooms, the shared player profiles, logins and the physics tick.
/// Everything here runs on the game loop.
/// </summary>
public sealed class Lobby
{
    private const string ClientHashMarker = "|rph-client-hash=";

    private readonly IGameScheduler _loop;
    private readonly TimeProvider _clock;
    private readonly ServerOptions _options;
    private readonly ILogger _log;
    private readonly Dictionary<string, Room> _rooms = new(StringComparer.Ordinal);
    private readonly List<Room> _roomList = [];
    private readonly Dictionary<string, PlayerProfile> _profiles = new(StringComparer.Ordinal);
    private readonly HashSet<PoolTable> _ticking = [];
    private readonly List<PoolTable> _tickScratch = [];

    public Lobby(IGameScheduler loop, IPoolPersistence database, TimeProvider clock, ServerOptions options, ILogger<Lobby> log)
    {
        _loop = loop;
        Database = database;
        _clock = clock;
        _options = options;
        _log = log;
    }

    public IPoolPersistence Database { get; }

    public long NowMilliseconds => _clock.GetUtcNow().ToUnixTimeMilliseconds();

    public DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    public IReadOnlyList<Room> Rooms => _roomList;

    public IReadOnlyDictionary<string, PlayerProfile> Profiles => _profiles;

    /// <summary>
    /// The random numbers the tables' games draw (the 9-ball rack shuffle); null for the shared generator. Tests seed
    /// it so a session plays the same every time.
    /// </summary>
    internal Func<double>? MathRandom { get; set; }

    /// <summary>
    /// Called with every table's physics as it's made (null: the defaults). Tests replaying a session recorded on the
    /// original physics turn on the switches it had (<see cref="PoolContext.LegacyCushionBounce"/>, ...).
    /// </summary>
    internal Action<PoolContext>? ConfigurePhysics { get; set; }

    /// <summary>Creates the rooms; their order fixes each room's port index.</summary>
    public void LoadRooms(IEnumerable<PoolRoom> rows)
    {
        foreach (var row in rows)
        {
            if (_rooms.ContainsKey(row.Name))
            {
                continue; // Same name in several countries: the original kept the last; the first is as good and stable.
            }

            var room = new Room(this, _roomList.Count, row);
            _rooms.Add(row.Name, room);
            _roomList.Add(room);
        }

        _log.LogInformation("Loaded {Count} pool rooms", _roomList.Count);
    }

    public Room? FindRoom(string yport) => _rooms.GetValueOrDefault(yport);

    /// <summary>
    /// A client opens a room. <paramref name="createLink"/> receives the room's port index
    /// and must send the transport's open reply before returning. Returns null if there is no such room.
    /// </summary>
    public ClientSession? OpenSession(string yport, Func<int, IClientLink> createLink)
    {
        var room = FindRoom(yport);

        if (room is null)
        {
            return null;
        }

        var link = createLink(room.Index);
        var session = new ClientSession(this, room, link);
        using var ready = ServerMessage.Create(ServerMessageId.RoomReady);
        session.Send(ready);

        return session;
    }

    /// <summary>One 15 ms physics tick for every table with a game.</summary>
    public void Tick()
    {
        if (_ticking.Count == 0)
        {
            return;
        }

        // A copy, because a tick can start or stop tables ticking; reused rather than allocated every 15 ms.
        _tickScratch.AddRange(_ticking);

        try
        {
            foreach (var table in _tickScratch)
            {
                try
                {
                    table.Tick();
                }
                catch (Exception exception)
                {
                    _log.LogError(exception, "Physics error on table {Table}", table);
                    StopTicking(table);
                }
            }
        }
        finally
        {
            _tickScratch.Clear();
        }
    }

    internal void StartTicking(PoolTable table) => _ticking.Add(table);

    internal void StopTicking(PoolTable table) => _ticking.Remove(table);

    internal int TickingCount => _ticking.Count;

    /// <summary>Runs <paramref name="then"/> on the game loop when <paramref name="task"/> finishes successfully.</summary>
    internal void RunAfter<T>(Task<T> task, Action<T> then, Action<Exception>? failed = null)
    {
        void Complete(Task<T> finished) => _loop.Post(() =>
        {
            if (finished.IsCompletedSuccessfully)
            {
                then(finished.Result);
            }
            else
            {
                failed?.Invoke(finished.Exception?.GetBaseException() ?? new TaskCanceledException());
            }
        });

        if (task.IsCompleted)
        {
            Complete(task);
        }
        else
        {
            task.ContinueWith(Complete, TaskScheduler.Default);
        }
    }

    /// <summary>
    /// The login (the first message on a room channel): cookie <c>id=&lt;name&gt;</c>, session token, agent (with
    /// the client hash), language. Checks the account and token, loads the profile, refuses banned players, then
    /// replies with the name and enters the room.
    /// </summary>
    internal void HandleLogin(ClientSession session, ClientMessage message)
    {
        if (message is not ClientMessage.Login (var cookie, var token, var agent, var internationalCode))
        {
            throw new System.IO.InvalidDataException($"Expected the login, got {message.Id}");
        }

        session.Cookie = cookie;
        session.InternationalCode = internationalCode;
        var room = session.Room!;

        if (!cookie.StartsWith("id=", StringComparison.Ordinal))
        {
            room.Alert(session, "Invalid cookie");
            session.Close();

            return;
        }

        var name = cookie[3..];

        session.Agent = StripClientHash(agent);
        var clientHash = ExtractClientHash(agent);

        session.LoginPending = true;
        var needPlayer = !_profiles.ContainsKey(name);
        StartLoginLoad(session, name, token, clientHash, needPlayer);
    }

    private void StartLoginLoad(ClientSession session, string name, string token, string? clientHash, bool needPlayer)
    {
        RunAfter(LoadLoginAsync(name, token, session.Ip, needPlayer), data => FinishLogin(session, name, token, clientHash, data), exception =>
        {
            _log.LogError(exception, "Login of {Name} failed", name);

            if (!session.IsClosed)
            {
                session.Room?.Alert(session, "Unable to load your room profile right now. Please try joining again.");
                session.Close();
            }
        });
    }

    private sealed record LoginData(LoginCheck Check, PlayerSnapshot? Player, IReadOnlyList<KeyValuePair<string, string>> Preferences);

    private async Task<LoginData> LoadLoginAsync(string name, string token, string ip, bool needPlayer)
    {
        var check = await Database.CheckLoginAsync(name, token);

        if (check != LoginCheck.Ok)
        {
            return new LoginData(check, null, []);
        }

        var player = needPlayer ? await Database.LoadPlayerAsync(name, ip) : null;

        if (needPlayer && player is null)
        {
            return new LoginData(LoginCheck.UnknownName, null, []);
        }

        var preferences = await Database.LoadPreferencesAsync(name);

        return new LoginData(check, player, preferences);
    }

    private void FinishLogin(ClientSession session, string name, string token, string? clientHash, LoginData data)
    {
        if (session.IsClosed)
        {
            return;
        }

        var room = session.Room!;

        switch (data.Check)
        {
            case LoginCheck.UnknownName:
                room.Alert(session, "Login invalid or not exist");
                session.Close();
                return;
            case LoginCheck.InvalidToken:
                room.Alert(session, "Invalid login");
                session.Close();
                return;
        }

        // The original checked the client version after the account and token.
        if (_options.RequiredClientHash.Length > 0
            && !string.Equals(_options.RequiredClientHash, clientHash, StringComparison.OrdinalIgnoreCase))
        {
            _log.LogInformation("Rejected {Name}: client hash {Actual} does not match", name, clientHash ?? "(none)");
            room.Alert(session, "Client version does not match the current version. Please refresh the page or reinstall the launcher.");
            session.Close();

            return;
        }

        if (!_profiles.TryGetValue(name, out var profile))
        {
            if (data.Player is null)
            {
                // The profile was cached when the login started but has been released since: load it after all.
                StartLoginLoad(session, name, token, clientHash, needPlayer: true);
                return;
            }

            // The original gave a new profile the connection's address, used to spread bans by IP.
            profile = new PlayerProfile(data.Player with { Ip = session.Ip }, Database, _clock);
            _profiles.Add(name, profile);
        }

        session.AttachProfile(profile);

        if (profile.GetBan() is { Type: BanType.Ban } ban)
        {
            var until = ban.IsForever ? "forever" : $"until {FormatDate(ban.Until)}";
            room.Alert(session, $"Your are banned from the game {until}.\r\nReason: {ban.Reason}");
            session.Close();

            return;
        }

        using (var loggedIn = ServerMessage.Create(ServerMessageId.LoggedIn).Text(name))
        {
            session.Send(loggedIn);
        }

        room.AddId(session, data.Preferences);
        session.State = 1;
        session.ResumeInput();
    }

    /// <summary>The original never actually evicted profiles (it removed by the wrong key).</summary>
    internal void ReleaseProfile(ClientSession session, PlayerProfile profile)
    {
        profile.RemoveListener(session);

        if (profile.Listeners.Count == 0 && _profiles.TryGetValue(profile.Name, out var current) && ReferenceEquals(current, profile))
        {
            _profiles.Remove(profile.Name);
        }
    }

    public void Close()
    {
        foreach (var room in _roomList)
        {
            room.Close();
        }

        _ticking.Clear();
    }

    internal void LogCommandError(ClientSession session, Exception exception) =>
        _log.LogWarning(exception, "Closing {Name} ({Ip}) after a bad command", session.Name ?? "(login)", session.Ip);

    internal void LogClientError(ClientSession session, string error) =>
        _log.LogWarning("Client error reported by {Name}:\n{Error}", session.Name, error);

    internal void LogTableError(Table table, Exception exception) => _log.LogError(exception, "Could not open table {Table}", table);

    internal static string? ExtractClientHash(string? agent)
    {
        if (agent is null)
        {
            return null;
        }

        var markerIndex = agent.IndexOf(ClientHashMarker, StringComparison.Ordinal);

        if (markerIndex < 0)
        {
            return null;
        }

        var hash = agent[(markerIndex + ClientHashMarker.Length)..];
        var end = hash.IndexOf('|');

        return (end >= 0 ? hash[..end] : hash).Trim().ToLowerInvariant();
    }

    internal static string StripClientHash(string agent)
    {
        var markerIndex = agent.IndexOf(ClientHashMarker, StringComparison.Ordinal);
        return markerIndex < 0 ? agent : agent[..markerIndex];
    }

    /// <summary>The original's date layout (<c>Wed Nov 04 17:41:00 UTC 2026</c>), in UTC.</summary>
    internal static string FormatDate(DateTime utc) =>
        utc.ToString("ddd MMM dd HH:mm:ss 'UTC' yyyy", CultureInfo.InvariantCulture);
}
