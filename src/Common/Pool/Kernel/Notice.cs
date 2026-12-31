namespace YPool.Common.Pool.Kernel;

/// <summary>What a player is told of a command somebody gave.</summary>
public enum Notice
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>They have been invited to the table.</summary>
    Invited,

    /// <summary>The player they invited said no.</summary>
    Declined,

    /// <summary>They have been booted from the table.</summary>
    Booted,

    /// <summary>Their opponent won't cancel the game.</summary>
    WontCancel,
}
