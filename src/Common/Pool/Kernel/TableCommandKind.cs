namespace YPool.Common.Pool.Kernel;

/// <summary>What a player, or their screen, can ask of a table.</summary>
public enum TableCommandKind
{
    /// <summary>Come to the table, to watch or play.</summary>
    Come,

    /// <summary>Say yes to an invitation, which brings the player to the table.</summary>
    Accept,

    /// <summary>Turn an invitation down.</summary>
    Decline,

    /// <summary>Leave the table.</summary>
    Leave,

    /// <summary>Leave the room, or lose the connection to it.</summary>
    LeaveRoom,
    Sit,
    Stand,

    /// <summary>Press start, against the player opposite.</summary>
    Start,

    /// <summary>The player's screen confirms the start of the game, by itself.</summary>
    Confirm,
    Strike,
    PlaceBall,
    CallPocket,
    ChooseGroup,

    /// <summary>Training: rack the balls again.</summary>
    Rerack,
    Resign,

    /// <summary>Ask the opponent to cancel the game.</summary>
    AskToCancel,

    /// <summary>Say yes to that.</summary>
    Agree,

    /// <summary>Say no to it.</summary>
    Refuse,

    /// <summary>Cancel the game without the opponent, who has kept this player waiting too long.</summary>
    CancelAlone,

    /// <summary>Make that opponent forfeit it instead.</summary>
    Forfeit,
    SetPrivacy,
    Invite,
    Boot,
}
