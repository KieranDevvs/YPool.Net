using System;
using System.Collections.Generic;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>
/// What the server keeps of an open table besides its <see cref="TableState"/>, which is in the room's (<see cref="RoomTables"/>):
/// the balls, the potted ones on the rail, the shooter's cue, and what each player in the room was last told.
/// </summary>
public sealed class PoolTable
{
    private readonly Dictionary<int, byte[]> _told = [];
    private TableBalls _balls;
    private RailState _rail;

    internal PoolTable(int number, TableSettings settings, string description)
    {
        Number = number;
        Settings = settings;
        Description = description;
        _balls = TablePlay.Opened(settings);
    }

    public int Number { get; }

    public TableSettings Settings { get; }

    /// <summary>What its maker said of it, or nothing.</summary>
    public string Description { get; }

    public ref readonly TableBalls Balls => ref _balls;

    /// <summary>The potted balls, as every screen that has been there since shows them.</summary>
    public ref readonly RailState RailState => ref _rail;

    /// <summary>The cue and the spin mark of the shot that is being lined up.</summary>
    public CueView Cue { get; internal set; }

    /// <summary>When the game that is on, or was the last one, began.</summary>
    public DateTimeOffset Started { get; internal set; }

    /// <summary>The balls have changed: those that dropped go to the rail, and those that are back on the table leave it.</summary>
    internal void Change(in TableBalls after, bool struck)
    {
        _rail = Rail.Follow(struck ? Rail.Strike(_rail) : _rail, _balls.Balls, after.Balls);
        _balls = after;
    }

    /// <summary>15 ms pass on the rail.</summary>
    internal void TickRail() => _rail = Rail.Tick(_rail);

    /// <summary>Writes the balls as <paramref name="state"/>'s players may know them.</summary>
    internal void WriteBalls(WireWriter output, in TableState state) =>
        TableWire.WriteBalls(output, TablePlay.Seen(state, _balls), _rail, state.Game.Phase == RulesPhase.Moving);

    /// <summary>What <paramref name="player"/>'s screen was last told of the table while they weren't there, or null.</summary>
    internal byte[]? Told(int player) => _told.GetValueOrDefault(player);

    internal void Tell(int player, byte[]? told)
    {
        if (told is null)
        {
            _told.Remove(player);
        }
        else
        {
            _told[player] = told;
        }
    }

    public override string ToString() => $"#{Number}";
}
