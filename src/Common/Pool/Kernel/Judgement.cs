namespace YPool.Common.Pool.Kernel;

/// <summary>What the rules make of a shot.</summary>
/// <param name="State">The game as it goes on.</param>
/// <param name="Respot">The balls that go back to their spots: the cue ball, the 9.</param>
public readonly record struct Judgement(RulesState State, uint Respot);
