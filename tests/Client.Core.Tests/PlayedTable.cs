using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Room;
using YPool.Common.Pool.Kernel;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>A table on the real server (<see cref="InProcessServer"/>) and the real clients at it, who play on it.</summary>
internal sealed class PlayedTable
{
    private readonly InProcessServer _server;
    private readonly List<Guest> _guests = [];
    private readonly bool _recording;

    /// <param name="server">The server.</param>
    /// <param name="options">What the first player asks for.</param>
    /// <param name="recording">Every client records the shots.</param>
    /// <param name="players">Who sits down, seat by seat. The first one opens the table.</param>
    public PlayedTable(InProcessServer server, TableOptions options, bool recording, params string[] players)
    {
        _server = server;
        _recording = recording;
        var host = Connect(players[0]);
        host.Connection.Room.CreateTable(options);
        server.RunUntil(() => host.IsThere, 2_000);
        host.Table.Sit(0);
        server.RunUntil(() => host.Table.MySeat == 0, 2_000);

        if (players.Length > 1)
        {
            var other = Connect(players[1]);
            other.Connection.Room.JoinAndSit(Number, 1);
            server.RunUntil(() => other.IsThere && other.Table.MySeat == 1 && host.Table.Seats[1] is not null, 2_000);
        }
    }

    /// <summary>A client at the table.</summary>
    public sealed class Guest
    {
        private PoolTableClient? _table;

        public Guest(string name, InProcessServer.Connection connection, ShotRecorder? shots)
        {
            Name = name;
            Connection = connection;
            Shots = shots;
            connection.Room.JoinedTable += table => _table = table;
        }

        public string Name { get; }

        public InProcessServer.Connection Connection { get; }

        public ShotRecorder? Shots { get; }

        /// <summary>The table's news has come.</summary>
        public bool IsThere => _table is { State.There.IsEmpty: false };

        public PoolTableClient Table => _table!;
    }

    public IReadOnlyList<Guest> Guests => _guests;

    public int Number => _guests[0].Table.Number;

    public IEnumerable<PoolTableClient> Screens => _guests.Select(guest => guest.Table);

    /// <summary>Whose shot it is.</summary>
    public Guest Shooter => _guests.Single(guest => guest.Table.IsMyTurn);

    /// <summary>Everybody else at the table.</summary>
    public IEnumerable<Guest> Others => _guests.Where(guest => !guest.Table.IsMyTurn);

    /// <summary>The table by the rules, on the server.</summary>
    public TableState State => Tables.StateOf(Number);

    /// <summary>The balls on the server.</summary>
    public ref readonly TableBalls Balls => ref Tables[Number]!.Balls;

    private RoomTables Tables => _server.Lobby.FindRoom("beginner_lounge")!.Tables;

    /// <summary>Someone comes to watch.</summary>
    public Guest Come(string name)
    {
        var guest = Connect(name);
        guest.Connection.Room.JoinTable(Number);
        _server.RunUntil(() => guest.IsThere, 2_000);

        return guest;
    }

    /// <summary>Everyone who sits here presses start, and all the screens show the game.</summary>
    public void Start()
    {
        foreach (var guest in _guests.Where(guest => guest.Table.MySeat >= 0))
        {
            guest.Table.StartGame();
        }

        _server.RunUntil(() => Screens.All(table => table.IsRunning), 5_000);
    }

    /// <summary>Whoever's shot it is strikes the cue ball straight at a ball, and everything settles.</summary>
    /// <param name="length">How far the tip is from the ball's centre, in pixels: 10 more than the pull.</param>
    /// <param name="target">The ball to aim at, or else the first on the table.</param>
    /// <param name="spin">Where the cue strikes the ball.</param>
    /// <returns>The strike was taken.</returns>
    public bool Shoot(int length, int? target = null, Vec spin = default)
    {
        var table = Shooter.Table;

        return Shoot(table, TestStrike.At(table.Pool, length, target), spin);
    }

    /// <summary>The same, with the cue's tip at <paramref name="tip"/> from the ball's centre (16.16).</summary>
    public bool Shoot(PoolTableClient table, Vec tip, Vec spin = default)
    {
        var turn = State.Turn;

        if (!table.Strike(PoolRules.CueBall, tip, spin))
        {
            return false;
        }

        Settle(turn);

        return true;
    }

    /// <summary>Runs until every screen shows the turn after <paramref name="turn"/>, or that the game is over.</summary>
    public void Settle(int turn) => _server.RunUntil(() => Screens.All(table => !table.IsRunning || table.State.Turn > turn), 90_000);

    /// <summary>Where the balls are on the server.</summary>
    public string Places() => Places(Balls);

    /// <summary>Puts balls where a test wants them, on every screen.</summary>
    public void Put(params (int Ball, Vec Place)[] places) => Tables.Arrange(Number, State.Game, places);

    public static string Places(in TableBalls table)
    {
        var places = new string[Table.Count];

        for (var ball = 0; ball < places.Length; ball++)
        {
            places[ball] = $"{ball}:{table.Balls[ball].Place.X},{table.Balls[ball].Place.Y},{table.Balls[ball].Pocket}";
        }

        return string.Join(' ', places);
    }

    /// <summary>Where the balls are on a screen.</summary>
    public static string Places(PoolTableClient table) => Places(table.Pool.Engine.Now);

    private Guest Connect(string name)
    {
        var shots = _recording ? new ShotRecorder() : null;
        var guest = new Guest(name, _server.Connect(name, options: new ClientOptions { ShotRecorder = shots }), shots);
        _guests.Add(guest);

        return guest;
    }
}
