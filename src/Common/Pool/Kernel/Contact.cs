namespace YPool.Common.Pool.Kernel;

/// <summary>Something that happened to a ball: it hit a cushion or another ball, or dropped into a pocket, whose number is <paramref name="Other"/>.</summary>
public readonly record struct Contact(ContactKind Kind, int Ball, int Other);
