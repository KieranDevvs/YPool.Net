namespace YPool.Common.Pool.Kernel;

/// <summary>What the player's controls are waiting for.</summary>
public enum ControlStage
{
    /// <summary>No shot is theirs to make.</summary>
    Off,

    /// <summary>They are lining their shot up.</summary>
    Aiming,

    /// <summary>They put a ball down, and the server hasn't answered yet.</summary>
    Placed,

    /// <summary>They struck, and the server hasn't answered yet.</summary>
    Struck,
}
