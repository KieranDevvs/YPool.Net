namespace YPool.Common.Tests.Reference;

/// <summary>Something that happened in a tick of the reference (<see cref="Other"/> depends on <see cref="Kind"/>; -1 when none).</summary>
public readonly record struct ReferenceEvent(ReferenceEventKind Kind, int Ball, int Other);
