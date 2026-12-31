using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Room;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>A table in a <see cref="SimulatedRoom"/>, with the windows of everyone at it.</summary>
internal sealed class SimulatedTable
{
    private readonly SimulatedRoom _room;
    private readonly Dictionary<string, RoomApplet> _applets = [];

    /// <param name="room">The room.</param>
    /// <param name="options">What the first player asks for.</param>
    /// <param name="players">Who sits down, seat by seat. The first one opens the table and is its host.</param>
    public SimulatedTable(SimulatedRoom room, TableOptions options, params string[] players)
        : this(room, options, room.Enter(players[0]))
    {
        for (var seat = 0; seat < players.Length; seat++)
        {
            Sit(seat, players[seat]);
        }
    }

    /// <param name="room">The room.</param>
    /// <param name="options">What the host asks for.</param>
    /// <param name="host">Opens the table, and stays standing.</param>
    public SimulatedTable(SimulatedRoom room, TableOptions options, RoomApplet host)
    {
        _room = room;
        _applets[host.MyId!] = host;
        host.MakeTable(options);
        room.RunUntil(() => SimulatedRoom.WindowOf(host) is { State.There.IsEmpty: false }, "the table's window");
        Number = SimulatedRoom.WindowOf(host)!.Number;
    }

    public int Number { get; }

    /// <summary>The table by the rules, on the server.</summary>
    public TableState State => _room.Tables.StateOf(Number);

    /// <summary>The windows of everyone who is at the table.</summary>
    public IEnumerable<PoolTableWindow> Windows => _applets.Keys.Select(Find).OfType<PoolTableWindow>();

    /// <summary>The window of whoever's shot it is.</summary>
    public PoolTableWindow Shooter => Windows.Single(window => window.IsMyTurn());

    /// <summary>The window of the player whose shot it isn't.</summary>
    public PoolTableWindow Waiter => Windows.Single(window => window.MySitIndex >= 0 && !window.IsMyTurn());

    public RoomApplet AppletOf(string name) => _applets[name];

    public PoolTableWindow WindowOf(string name) => Find(name)!;

    /// <summary>The same, or null if they aren't at the table.</summary>
    public PoolTableWindow? Find(string name) => SimulatedRoom.WindowsOf(_applets[name]).FirstOrDefault(window => window.Number == Number);

    /// <summary>Someone comes to the table, and into the room if they aren't there yet.</summary>
    public PoolTableWindow Come(string name) => Come(_applets.GetValueOrDefault(name) ?? _room.Enter(name));

    /// <summary>Someone who is in the room comes to the table.</summary>
    public PoolTableWindow Come(RoomApplet applet)
    {
        var name = applet.MyId!;
        _applets[name] = applet;
        applet.JoinTable(Number);
        _room.RunUntil(() => Find(name) is { State.There.IsEmpty: false }, $"{name} at the table");

        return WindowOf(name);
    }

    /// <summary>Someone sits down, coming to the table first if they aren't there.</summary>
    public PoolTableWindow Sit(int seat, string name)
    {
        var window = _applets.ContainsKey(name) && Find(name) is { } here ? here : Come(name);
        window.Sit(seat);
        _room.RunUntil(() => window.MySitIndex == seat && Windows.All(other => other.Client.Seats[seat]?.Name == name), $"{name} in seat {seat}");

        return window;
    }

    /// <summary>Everyone who sits here presses Start Game, and every window shows the game.</summary>
    /// <param name="breaker">The seat that breaks, or else whichever is drawn.</param>
    public void Start(int? breaker = null)
    {
        var seated = Windows.Where(window => window.MySitIndex >= 0).ToList();
        var drawn = _room.Lobby.Drawn!;

        // Who breaks is a draw between two (so is the last pair of balls in the rack, which may as well be the same).
        if (breaker is { } seat)
        {
            _room.Lobby.Drawn = count => count == 2 ? seat : drawn(count);
        }

        _room.RunUntil(() => seated.All(window => window.StartGameButton.IsEnabled), "a game can start");

        foreach (var window in seated)
        {
            Pointer.Click(window.StartGameButton);
        }

        _room.RunUntil(() => Windows.All(window => window.Client.IsRunning), "the game");
        _room.Lobby.Drawn = drawn;
    }

    /// <summary>Whoever's shot it is strikes the cue ball straight at a ball, and everything settles.</summary>
    /// <param name="length">How far the tip is from the ball's centre, in pixels: 10 more than the pull.</param>
    /// <param name="target">The ball to aim at, or else the first on the table.</param>
    public void Shoot(int length, int? target = null)
    {
        var turn = State.Turn;
        var client = Shooter.Client;

        if (!client.Strike(PoolRules.CueBall, TestStrike.At(client.Pool, length, target), default))
        {
            throw new InvalidOperationException("The strike wasn't sent.");
        }

        Settle(turn);
    }

    /// <summary>Whoever's shot it is pulls the cue back.</summary>
    public void Pull(int pull) => Pull(Shooter, pull);

    /// <summary>
    /// The player of <paramref name="shooter"/> pulls the cue back with the right button of the mouse, and lets go: the shot goes where
    /// the cue lies.
    /// </summary>
    /// <param name="shooter">The window of whoever's shot it is.</param>
    /// <param name="pull">How far, in pixels.</param>
    public static void Pull(PoolTableWindow shooter, int pull)
    {
        var area = shooter.PoolArea;
        var tip = area.CueSprite.Tip;
        var cue = area.CueSprite.Cue;
        var scale = 1 / cue.Abs();
        var from = ((int)(tip.X + cue.X * scale * 40), (int)(tip.Y + cue.Y * scale * 40));
        var to = ((int)(from.Item1 + cue.X * scale * pull), (int)(from.Item2 + cue.Y * scale * pull));
        Pointer.Drag(area.PoolAimer, from, to, ModifierKeys.Meta);
    }

    /// <summary>Until every window shows a turn after <paramref name="turn"/>, or that the game is over.</summary>
    public void Settle(int turn) =>
        _room.RunUntil(() => Windows.All(window => !window.Client.IsRunning || window.State.Turn > turn), "the shot is over", 90_000);
}
