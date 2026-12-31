using System;

namespace YPool.Original.Pool;

/// <summary>Not game state: a handler, an owner, shared geometry, a log, the table properties.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
internal sealed class SnapshotIgnoreAttribute : Attribute
{
}
