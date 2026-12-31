namespace YPool.Original.Pool;

/// <summary>Selects a value object's generated constructor, which runs no logic: the snapshot then sets its state.</summary>
internal sealed class SnapshotBlank
{
    public static readonly SnapshotBlank Instance = new();

    private SnapshotBlank()
    {
    }
}
