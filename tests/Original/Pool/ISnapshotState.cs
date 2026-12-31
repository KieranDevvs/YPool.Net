namespace YPool.Original.Pool;

/// <summary>A type whose state the snapshot walks; implemented by the generated code for <see cref="SnapshotStateAttribute"/>.</summary>
internal interface ISnapshotState
{
    /// <summary>The value-object kind (<see cref="SnapshotStateAttribute.Kind"/>), or -1.</summary>
    int SnapshotKind { get; }

    /// <summary>Captures or restores every state member, base type first, under <paramref name="path"/>.</summary>
    void WalkSnapshot(SnapshotWalker walker, string path);
}
