namespace YPool.Common.Tests.Fuzz;

/// <summary>One broken rule: in which shot, at which of its ticks (0: just after the strike), by which ball (and the other one).</summary>
public sealed record FuzzViolation(FuzzViolationKind Kind, FuzzShot Shot, int Tick, int Ball, int Other, double Value, double Limit)
{
    public override string ToString() => Kind switch
    {
        FuzzViolationKind.Jump => $"{Shot}: tick {Tick}, ball {Ball} moved {Value:F2} px (its speed allows {Limit:F2})",
        FuzzViolationKind.Overlap => $"{Shot}: tick {Tick}, balls {Ball} and {Other} {Value:F2} px apart (less than {Limit:F2})",
        FuzzViolationKind.OffTable => $"{Shot}: tick {Tick}, ball {Ball} {Value:F2} px past the cushions",
        FuzzViolationKind.SpeedUp => $"{Shot}: tick {Tick}, ball {Ball} at {Value:F2} px a tick (the strike can make {Limit:F2} at most)",
        FuzzViolationKind.NeverStopped => $"{Shot}: still moving after {Tick} ticks",
        _ => $"{Shot}: played again, tick {Tick} differed",
    };
}
