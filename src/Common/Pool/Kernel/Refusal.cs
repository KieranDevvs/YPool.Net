namespace YPool.Common.Pool.Kernel;

/// <summary>Why a command is refused.</summary>
public enum Refusal
{
    /// <summary>It isn't.</summary>
    None,

    /// <summary>The table it was for has closed.</summary>
    Closed,
    AlreadyThere,
    NotThere,

    /// <summary>The player was booted from the table.</summary>
    Barred,
    NotInvited,
    NoSuchSeat,
    AlreadySeated,
    NotSeated,
    SeatTaken,

    /// <summary>The seat is kept for a player who has left it.</summary>
    SeatKept,
    GameRunning,

    /// <summary>The player it was pressed against isn't sitting opposite.</summary>
    NobodyOpposite,

    /// <summary>The game it was for isn't running.</summary>
    NoGame,

    /// <summary>The turn it was for is over.</summary>
    TooLate,

    /// <summary>The rules of the game don't allow it.</summary>
    NotAllowed,

    /// <summary>The player's last request to cancel hasn't been answered yet.</summary>
    AskedAlready,

    /// <summary>The opponent has refused, and no shot has been struck since.</summary>
    RefusedAlready,

    /// <summary>The request to cancel isn't open any more.</summary>
    NoRequest,

    /// <summary>The opponent hasn't kept the player waiting for long enough, or balls are moving.</summary>
    NotYet,

    /// <summary>The table was opened without forfeits.</summary>
    NoForfeits,
    NotHost,

    /// <summary>The host named themselves.</summary>
    Yourself,

    /// <summary>The invitation can't reach the player.</summary>
    NotReached,

    /// <summary>The player has no open invitation to the table.</summary>
    NoInvitation,

    /// <summary>Nobody can be booted from a rated game.</summary>
    RatedGameRunning,
}
