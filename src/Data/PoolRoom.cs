namespace YPool.Data;

/// <summary>A pool lobby room (legacy table <c>pool_rooms</c>).</summary>
public sealed class PoolRoom
{
    public string Name { get; set; } = "";

    public string Country { get; set; } = "us";

    public string? Label { get; set; }

    /// <summary>Listed in the room browser.</summary>
    public bool IsPublic { get; set; }

    public string WelcomeMessage { get; set; } = "";

    /// <summary>Players currently in the room (legacy <c>id_count</c>).</summary>
    public int OccupantCount { get; set; }
}
