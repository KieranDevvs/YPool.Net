namespace YPool.Common.Tests.Fuzz;

/// <summary>How far the checks let the physics go before calling it broken (see <see cref="ShotChecks"/>).</summary>
public sealed record FuzzLimits
{
    /// <summary>Balls' centres closer than this overlap (two radii are 20; a tick can leave them a little inside).</summary>
    public double MinimumDistance { get; init; } = 19;

    /// <summary>A tick may move a ball this many times the fastest any ball went at either end of the tick (a ball can be hit and stopped again within it)...</summary>
    public double JumpFactor { get; init; } = 1.5;

    /// <summary>... plus this many pixels (the engine's settling of balls at rest nudges them a pixel or so).</summary>
    public double JumpSlack { get; init; } = 2;

    /// <summary>No ball may go faster than this many times what the strike can make it go (<see cref="BatchShot.StrikeSpeed"/>)...</summary>
    public double SpeedFactor { get; init; } = 1.05;

    /// <summary>... plus this many pixels a tick.</summary>
    public double SpeedSlack { get; init; } = 0.5;
}
