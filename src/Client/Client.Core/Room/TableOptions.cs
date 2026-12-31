using YPool.Common.Pool.Kernel;

namespace YPool.Client.Core.Room;

/// <summary>What a player asks for when they open a table.</summary>
public sealed class TableOptions
{
    public bool Rated { get; init; } = true;

    public bool NineBall { get; init; }

    /// <summary>A one-player practice table (8-ball rack, or 9-ball if <see cref="NineBall"/>). It is never rated or timed.</summary>
    public bool Training { get; init; }

    /// <summary>A player who has kept the other one waiting for long enough can be made to forfeit (on by default).</summary>
    public bool AllowForceForfeit { get; init; } = true;

    /// <summary>Seconds per shot (null = no timer).</summary>
    public int? TimerSeconds { get; init; }

    public string? Description { get; init; }

    public TableSettings ToSettings() =>
        new(NineBall ? GameKind.NineBall : GameKind.EightBall, Training, Rated && !Training, Training ? 0 : TimerSeconds ?? 0, AllowForceForfeit);
}
