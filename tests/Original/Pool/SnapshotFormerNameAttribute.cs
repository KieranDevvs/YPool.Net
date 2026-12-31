using System;

namespace YPool.Original.Pool;

/// <summary>
/// The member's name before it was renamed, so state saved by name before the rename still loads (see
/// <see cref="PoolSnapshot.FromNamed"/>). Add one when renaming a member of a snapshot state type.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
internal sealed class SnapshotFormerNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
