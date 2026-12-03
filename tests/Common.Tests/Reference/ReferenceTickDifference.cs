namespace YPool.Common.Tests.Reference;

/// <summary>A tick of a shot where the engine and the reference differ, and how.</summary>
public sealed record ReferenceTickDifference(
    long Seed,
    long Shot,
    int Tick,
    int Ball,
    double Position,
    double Velocity,
    ReferenceDifferenceKind Kind,
    string ReferenceEvents,
    string EngineEvents)
{
    public override string ToString() => System.FormattableString.Invariant(
        $"seed {Seed} shot {Shot} tick {Tick} ball {Ball}: {Position:G4} px, {Velocity:G4} px/tick, {Kind}; reference [{ReferenceEvents}]; engine [{EngineEvents}]");
}
