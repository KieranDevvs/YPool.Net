namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The opening break's extra power: whether this shot has it, whether the first contact still has to set it, and what it
/// multiplies by.
/// </summary>
public readonly record struct Boost(bool On, bool Pending, int Factor);
