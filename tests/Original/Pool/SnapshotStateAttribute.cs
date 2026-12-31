using System;

namespace YPool.Original.Pool;

/// <summary>
/// The type's fields are game state: the snapshot's walk over them is generated (see <see cref="PoolSnapshot"/>).
/// A value object, owned by whatever holds it and restored as a fresh object, has a <see cref="Kind"/>: its
/// number in a snapshot, which must never change (new kinds take the next number).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class SnapshotStateAttribute : Attribute
{
    public int Kind { get; set; } = -1;
}
