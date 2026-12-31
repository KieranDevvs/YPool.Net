namespace YPool.Common.Pool.Kernel;

/// <summary>What happens first within the rest of a tick, and when.</summary>
public readonly record struct Meeting(int Time, Contact Contact);
