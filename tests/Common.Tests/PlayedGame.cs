using System;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Tests;

/// <summary>
/// One game after another at one table, by the rules and the physics that the server plays them by
/// (<see cref="TablePlay"/>), without the server: player 1 sits in seat 0, and player 2 opposite. Time doesn't pass, so no clock runs out.
/// </summary>
public sealed class PlayedGame
{
    /// <summary>A shot that hasn't stopped after this many ticks is cut short (none do).</summary>
    private const int MostTicks = 20_000;

    private const int Number = 1;

    private readonly Func<int, int> _draw;
    private RoomState _room;
    private TableBalls _balls;
    private ContactLog _log;
    private int _logged;

    /// <param name="settings">What the table is opened with.</param>
    /// <param name="draw">Draws one of so many numbers from 0. Without it nothing is drawn: seat 0 breaks, and every draw is 0.</param>
    public PlayedGame(TableSettings settings, Func<int, int>? draw = null)
    {
        _draw = draw ?? (_ => 0);
        Settings = settings;
        _room = RoomRules.OpenTable(RoomRules.Open(), settings, 1, 0);
        _balls = TablePlay.Opened(settings);
        Must(TableCommandKind.Sit, 0);

        if (!settings.Training)
        {
            Must(TableCommandKind.Come, 1);
            Must(TableCommandKind.Sit, 1, 1);
        }
    }

    public TableSettings Settings { get; }

    public TableState Table => _room.Tables[Number];

    /// <summary>The game by its rules.</summary>
    public RulesState Rules => Table.Game;

    public ref readonly TableBalls Balls => ref _balls;

    /// <summary>How the next games are racked, instead of by <c>draw</c>.</summary>
    public Draws? Draws { get; set; }

    /// <summary>What happened in the last tick, in order.</summary>
    public ReadOnlySpan<Contact> LastContacts => ((ReadOnlySpan<Contact>)_log)[.._logged];

    /// <summary>The settings of <c>8ball</c>, <c>9ball</c>, <c>training</c> or <c>9training</c>.</summary>
    public static TableSettings SettingsOf(string game) => new(
        game is "9ball" or "9training" ? GameKind.NineBall : GameKind.EightBall,
        game is "training" or "9training",
        Rated: false,
        Timer: 0,
        Forfeits: true);

    /// <summary>A new game, with its first shot to play.</summary>
    public void Start()
    {
        for (var seat = 0; !TableRules.IsRunning(Table); seat++)
        {
            Must(TableCommandKind.Start, seat);
        }

        for (var seat = 0; Rules.Phase == RulesPhase.Confirming; seat++)
        {
            Must(TableCommandKind.Confirm, seat);
        }
    }

    /// <summary>Seat <paramref name="seat"/> asks for something. Gives why it was refused, or none.</summary>
    /// <param name="seat">The seat.</param>
    /// <param name="kind">What it asks for.</param>
    /// <param name="choice">The ball, pocket, group or seat.</param>
    /// <param name="aim">What else a move says.</param>
    public Refusal Do(int seat, TableCommandKind kind, int choice = 0, Aim aim = default)
    {
        var opposite = Settings.Training ? TableRules.Nobody : 2 - seat;
        var command = new TableCommand(kind, seat + 1, Table.Opening, Table.GameNumber, Table.Turn, opposite, choice, false);
        var isStart = kind is TableCommandKind.Start or TableCommandKind.Rerack;
        var (room, balls, why) = TablePlay.Do(_room, _balls, Number, command, aim, new TableFacts(false, false, false, isStart ? _draw(2) : 0), isStart ? Draws ?? RackDraws.From(_draw) : RackDraws.None, 0);
        _room = room;
        _balls = balls;

        return why;
    }

    private void Must(TableCommandKind kind, int seat, int choice = 0)
    {
        if (Do(seat, kind, choice) is var why and not Refusal.None)
        {
            throw new InvalidOperationException($"{kind} was refused: {why}");
        }
    }

    /// <summary>Whoever's shot it is strikes, as their screen would. Gives whether it was accepted.</summary>
    /// <param name="ball">The ball struck.</param>
    /// <param name="tip">Where the cue's tip is, from the ball's centre.</param>
    /// <param name="spin">Where on the ball it strikes.</param>
    public bool Strike(int ball, Vec tip, Vec spin = default) =>
        Do(Rules.Turn, TableCommandKind.Strike, ball, new Aim(tip, spin, Aiming.Ahead(_balls.Balls, ball, tip).Ball, default)) == Refusal.None;

    /// <summary>Whoever's shot it is puts a ball at (x, y). Gives whether it was accepted.</summary>
    public bool Place(int ball, Fixed x, Fixed y) =>
        Do(Rules.Turn, TableCommandKind.PlaceBall, ball, new Aim(default, default, 0, new Vec(x.Raw, y.Raw))) == Refusal.None;

    /// <summary>A tick. Once the balls have stopped, the shot is judged. Gives whether they still move.</summary>
    public bool Tick() => TablePlay.Tick(ref _room, ref _balls, Number, ref _log, ref _logged, 0);

    /// <summary>The shot goes on to its end, and is judged.</summary>
    public void Finish()
    {
        for (var tick = 0; tick < MostTicks && Tick(); tick++)
        {
        }
    }
}
