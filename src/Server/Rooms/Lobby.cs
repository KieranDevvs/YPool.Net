using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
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

    /// <summary>How often a sign-in that is in use is written down as such, in milliseconds.</summary>
    private const long KeepSignedInEvery = 60 * 60 * 1000;

    private readonly IGameScheduler _loop;
    private readonly TimeProvider _clock;
    private readonly ServerOptions _options;
    private readonly ILogger _log;
    private readonly Dictionary<string, Room> _rooms = new(StringComparer.Ordinal);
    private readonly List<Room> _roomList = [];
    private long _keepSignedInAt = KeepSignedInEvery;
    private readonly Dictionary<string, PlayerProfile> _profiles = new(StringComparer.Ordinal);

    // The logins whose player's profile is on its way from the database.
    private readonly HashSet<ClientSession> _awaiting = [];

    // The bans that have an end, by name. The database keeps one thing for each player, and that may be a mute that goes on for longer.
    private readonly Dictionary<string, BanSnapshot> _shortBans = new(StringComparer.Ordinal);

    // What those who have left in the last minute had asked for, and when they left.
    private readonly Dictionary<string, (RequestLimits Limits, long At)> _leftLately = new(StringComparer.Ordinal);
    private readonly long _opened;

    public Lobby(IGameScheduler loop, IPoolPersistence database, TimeProvider clock, ServerOptions options, ILogger<Lobby> log)
    {
        _loop = loop;
        Database = database;
        _clock = clock;
        _options = options;
        _log = log;
        _opened = clock.GetTimestamp();
        Epoch = clock.GetUtcNow().ToUnixTimeMilliseconds();
    }

    public IPoolPersistence Database { get; }

    /// <summary>
    /// When this server started: a player's screen remembers which results it has shown, by number, and the numbers start again with
    /// the server.
    /// </summary>
    public long Epoch { get; }

    /// <summary>The time by the calendar.</summary>
    public DateTimeOffset Now => _clock.GetUtcNow();

    /// <summary>The time that games and limits go by: since the server started. Setting the computer's clock doesn't change it.</summary>
    public long ElapsedMilliseconds => (long)_clock.GetElapsedTime(_opened).TotalMilliseconds;

    public DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    public IReadOnlyList<Room> Rooms => _roomList;

    public IReadOnlyDictionary<string, PlayerProfile> Profiles => _profiles;

    /// <summary>
    /// Draws one of so many numbers from 0, in place of <see cref="Draw"/>'s own. For tests: a session plays the same every time.
    /// </summary>
    internal Func<int, int>? Drawn { get; set; }

    /// <summary>
    /// One of <paramref name="count"/> numbers from 0, all as likely: who goes first, the rack, the break's power. No player can
    /// work out the next one from those before it.
    /// </summary>
    internal int Draw(int count) => Drawn is { } drawn ? drawn(count) : RandomNumberGenerator.GetInt32(count);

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

    /// <summary>15 ms have gone by, for every table.</summary>
    public void Tick()
    {
        KeepSignedIn();

        foreach (var room in _roomList)
        {
            room.Tables.Tick();
        }
    }

    /// <summary>Whoever is in a room is using their sign-in. Written down once an hour, in case the server stops without a word.</summary>
    private void KeepSignedIn()
    {
        if (ElapsedMilliseconds < _keepSignedInAt)
        {
            return;
        }

        _keepSignedInAt = ElapsedMilliseconds + KeepSignedInEvery;

        foreach (var session in _roomList.SelectMany(room => room.Ids))
        {
            KeepSignedIn(session);
        }
    }

    internal void KeepSignedIn(ClientSession session)
    {
        if (session is { Name: { } name, SessionToken: { } token })
        {
            Database.KeepSignedIn(name, token);
        }
    }

    /// <summary>The player has another password: whoever is in a room as them with an earlier sign-in has to sign in again.</summary>
    internal void SignOutOthers(string name, string token)
    {
        foreach (var session in _roomList.SelectMany(room => room.Ids).Where(session => session.Name == name && session.SessionToken != token).ToList())
        {
            session.ShowOut(RoomExit.SignInAgain, "The password was changed. Sign in again.");
        }
    }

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
        if (message is not ClientMessage.Login (var cookie, var token, var agent, var internationalCode, var carriesOn, var screen))
        {
            throw new System.IO.InvalidDataException($"Expected the login, got {message.Id}");
        }

        session.Cookie = cookie;
        session.InternationalCode = internationalCode;
        session.SessionToken = token;
        session.LoginNumber = carriesOn;
        session.Screen = screen;
        var room = session.Room!;

        if (!cookie.StartsWith("id=", StringComparison.Ordinal))
        {
            session.ShowOut(RoomExit.SignInAgain, "Invalid cookie");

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
        if (needPlayer)
        {
            session.Awaited = name;
            session.IsAwaitedOld = false;
            _awaiting.Add(session);
        }

        void Finish(LoginData data)
        {
            _awaiting.Remove(session);
            FinishLogin(session, name, token, clientHash, data);
        }

        RunAfter(LoadLoginAsync(session, name, token, IsRequiredVersion(clientHash), needPlayer), Finish, exception =>
        {
            _awaiting.Remove(session);
            _log.LogError(exception, "Login of {Name} failed", name);

            if (!session.IsClosed)
            {
                session.ShowOut(RoomExit.TryAgain, "Unable to load your room profile right now. Please try joining again.");
            }
        });
    }

    private sealed record LoginData(LoginCheck Check, long? Number, PlayerSnapshot? Player, IReadOnlyList<KeyValuePair<string, string>> Preferences);

    private async Task<LoginData> LoadLoginAsync(ClientSession session, string name, string token, bool isRequiredVersion, bool needPlayer)
    {
        var room = session.Room!;
        var carriesOn = session.LoginNumber;

        // One that comes in by itself, without knowing that it has been in, is only right if its player hasn't gone in elsewhere. What it
        // finds may be its own: a line that has died without our noticing, before our answer was through.
        var isInTheWay = carriesOn == ClientMessage.Login.ByItself && room.GetId(name) is { } other && (session.Screen == 0 || other.Screen != session.Screen);
        var check = await Database.CheckLoginAsync(name, token);

        if (check != LoginCheck.Ok)
        {
            return new LoginData(check, 0, null, []);
        }

        var player = needPlayer ? await Database.LoadPlayerAsync(name, session.Ip) : null;

        if (needPlayer && player is null)
        {
            return new LoginData(LoginCheck.UnknownName, 0, null, []);
        }

        var preferences = await Database.LoadPreferencesAsync(name);

        // Known already if the profile had to be loaded after all (FinishLogin). One that will be refused doesn't count.
        long? number = isInTheWay ? null : 0;

        if (isRequiredVersion && !isInTheWay)
        {
            number = await Database.EnterRoomAsync(name, room.Yport, Math.Max(carriesOn, 0));
        }

        return new LoginData(check, number, player, preferences);
    }

    private bool IsRequiredVersion(string? clientHash) =>
        _options.RequiredClientHash.Length == 0 || string.Equals(_options.RequiredClientHash, clientHash, StringComparison.OrdinalIgnoreCase);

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
                session.ShowOut(RoomExit.SignInAgain, "Login invalid or not exist");
                return;
            case LoginCheck.InvalidToken:
                session.ShowOut(RoomExit.SignInAgain, "Invalid login");
                return;
        }

        // The original checked the client version after the account and token.
        if (!IsRequiredVersion(clientHash))
        {
            _log.LogInformation("Rejected {Name}: client hash {Actual} does not match", name, clientHash ?? "(none)");
            session.ShowOut(RoomExit.OtherVersion, "Client version does not match the current version. Please refresh the page or reinstall the launcher.");

            return;
        }

        // A screen that comes back by itself, or whose login took longer, must not throw out the one its player went on with.
        if (data.Number is not { } number || (room.GetId(name) is { } there && there.LoginNumber > number))
        {
            session.ShowOut(RoomExit.OtherScreen, "You have come into the room on another screen since");

            return;
        }

        session.LoginNumber = number;

        if (!_profiles.TryGetValue(name, out var profile))
        {
            if (data.Player is null || session.IsAwaitedOld)
            {
                // The profile was cached when the login started but has been released since, or a game has changed it on its way: load it (again).
                StartLoginLoad(session, name, token, clientHash, needPlayer: true);
                return;
            }

            // The original gave a new profile the connection's address, used to spread bans by IP.
            profile = new PlayerProfile(data.Player with { Ip = session.Ip }, _leftLately.Remove(name, out var left) ? left.Limits : new RequestLimits(), Database, _clock);
            _profiles.Add(name, profile);
        }

        session.AttachProfile(profile);

        if (BanOf(profile) is { } ban)
        {
            var until = ban.IsForGood ? "forever" : $"until {FormatDate(ban.Until)}";
            session.ShowOut(RoomExit.Banned, $"Your are banned from the game {until}.\r\nReason: {ban.Reason}");

            return;
        }

        using (var loggedIn = ServerMessage.Create(ServerMessageId.LoggedIn).Text(name).Long(number))
        {
            session.Send(loggedIn);
        }

        room.AddId(session, data.Preferences);
        session.State = 1;
        session.ResumeInput();
    }

    /// <summary>
    /// The original never actually evicted profiles (it removed by the wrong key). What the player has asked for is kept for a little longer:
    /// their limits stay as they are if they come straight back.
    /// </summary>
    internal void ReleaseProfile(ClientSession session, PlayerProfile profile)
    {
        profile.RemoveListener(session);

        if (profile.Listeners.Count == 0 && _profiles.TryGetValue(profile.Name, out var current) && ReferenceEquals(current, profile))
        {
            _profiles.Remove(profile.Name);
            var now = ElapsedMilliseconds;

            foreach (var (name, left) in _leftLately)
            {
                if (now - left.At >= RequestLimits.Memory)
                {
                    _leftLately.Remove(name);
                }
            }

            _leftLately[profile.Name] = (profile.Limits, now);
        }
    }

    /// <summary>
    /// Bans or mutes a player, for so many minutes or for good (-1). It reaches them at once, whichever rooms they are in, and also if they
    /// are just signing in, or aren't here. Only an admin's order, not the server's own doing, can cut short the ban or mute that a player
    /// has (<see cref="BanSnapshot.GivesWayTo"/>).
    /// </summary>
    internal void Ban(string name, BanType type, int minutes, string reason, string admin, bool isOrder)
    {
        var ban = new BanSnapshot(type, UtcNow, PlayerProfile.Clamp(type, minutes), reason);

        if (type == BanType.Ban)
        {
            foreach (var over in _shortBans.Where(kept => kept.Value.HasEnded(ban.Date)).Select(kept => kept.Key).ToArray())
            {
                _shortBans.Remove(over);
            }

            _shortBans.Remove(name);

            if (!ban.IsForGood)
            {
                _shortBans.Add(name, ban);
            }
        }

        if (_profiles.TryGetValue(name, out var profile))
        {
            profile.TakeBan(ban, admin, isOrder);
        }
        else
        {
            Database.Ban(name, ban, admin, null, isOrder);
        }

        LookUpAgain(name);
    }

    /// <summary>The ban that keeps a player out, or null.</summary>
    private BanSnapshot? BanOf(PlayerProfile profile) =>
        _shortBans.TryGetValue(profile.Name, out var ban) && !ban.HasEnded(UtcNow) ? ban
        : profile.GetBan() is { Type: BanType.Ban } kept ? kept
        : null;

    /// <summary>What the database has on a player has changed: whoever is just signing in as them may have been given what it was before.</summary>
    private void LookUpAgain(string name)
    {
        foreach (var session in _awaiting.Where(session => session.Awaited == name))
        {
            session.IsAwaitedOld = true;
        }
    }

    /// <summary>
    /// A rated game is over. Both players' ratings change, by how they stand now, and the game is kept, wherever the two are: whoever
    /// has left has their rating looked up first. <paramref name="log"/> is given a line about each.
    /// </summary>
    internal void RecordGame(RatedGame game, Action<string> log) =>
        WithRating(game.Player0, first => WithRating(game.Player1, second => RecordGame(game, [first, second], log)));

    private void WithRating(string name, Action<int> then)
    {
        if (_profiles.TryGetValue(name, out var profile))
        {
            then(profile.Rating);

            return;
        }

        RunAfter(
            Database.LoadStatsAsync(name),
            stats => then(stats?.Rating ?? PoolProfile.InitialRating),
            exception => _log.LogError(exception, "A game of {Name}'s couldn't be recorded", name));
    }

    private void RecordGame(RatedGame game, int[] ratings, Action<string> log)
    {
        string[] names = [game.Player0, game.Player1];
        int[] results = game.Winner == 0 ? [Ratings.Won, Ratings.Lost] : [Ratings.Lost, Ratings.Won];
        var after = Ratings.Compute(ratings, results);

        for (var seat = 0; seat < names.Length; seat++)
        {
            var change = after[seat] - ratings[seat];
            var outcome = seat == game.Winner ? GameOutcome.Win : GameOutcome.Loss;
            Database.RecordResult(names[seat], outcome, change);

            if (_profiles.TryGetValue(names[seat], out var profile))
            {
                profile.OnResult(change);
            }

            LookUpAgain(names[seat]);

            log($"{names[seat]} has old rating {ratings[seat]} and now have the new rating {after[seat]}"
                + $"{(change != 0 ? $" ({change.ToString("+0;-0", CultureInfo.InvariantCulture)})" : "")}");
        }

        Database.InsertGame(GameHistory.RecordOf(game, ratings, after, results));
    }

    public void Close()
    {
        foreach (var room in _roomList)
        {
            room.Close();
        }
    }

    internal void LogCommandError(ClientSession session, Exception exception) =>
        _log.LogWarning(exception, "Closing {Name} ({Ip}) after a bad command", session.Name ?? "(login)", session.Ip);

    internal void LogClientError(ClientSession session, string error) =>
        _log.LogWarning("Client error reported by {Name}:\n{Error}", session.Name, error);

    internal void LogTableError(Room room, int table, Exception exception) =>
        _log.LogError(exception, "Table {Table} in {Room} failed, and was closed", table, room.Yport);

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
