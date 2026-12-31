namespace YPool.Common.Pool.Kernel;

/// <summary>
/// A ball: where its centre is, how it moves, what its slide looked like, and which pocket it is in (<see cref="Table.InPlay"/>:
/// on the table; <see cref="Table.Absent"/>: not in this game).
/// </summary>
public readonly record struct Ball(Vec Place, Motion Motion, Slide Slide, int Pocket);
