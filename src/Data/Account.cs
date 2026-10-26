using System;

namespace YPool.Data;

/// <summary>A player account (legacy table <c>ids</c>).</summary>
public sealed class Account
{
    public const int NameMaxLength = 32;

    public string Name { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public AccountStatus Status { get; set; }

    /// <summary>Permission flags shared by every game (bit 2 = admin).</summary>
    public long Flags { get; set; }

    /// <summary>Public flags shown to other players (bit 0 = hiding the "star").</summary>
    public int MoreFlags { get; set; }

    /// <summary><c>pbkdf2$iterations$saltHex$hashHex</c>, or a legacy plaintext password (upgraded on login).</summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>The session token the client presents to the game server (legacy <c>ycookie</c>; null = logged out).</summary>
    public string? SessionToken { get; set; }

    public DateTime SessionExpiresAt { get; set; }

    public string Email { get; set; } = "";

    public string Ip { get; set; } = "0.0.0.0";

    public DateTime LastAccessAt { get; set; }

    public short Avatar { get; set; }

    // Client preferences, sent to the client when it enters a room and changed with message 20.
    // Column names keep the legacy keys because the protocol addresses them by those keys.
    public int GamesCommonSound { get; set; } = 1;
    public int ProwlerG { get; set; } = 2;
    public int GamesCommonProfanity { get; set; } = 1;
    public int GamesCommonHidestar { get; set; }
    public int GamesCommonSmallwindows { get; set; }
    public int GamesCommonAutomove { get; set; } = 1;
    public string PoolTableColor { get; set; } = "Classic";
    public int PoolCueTap { get; set; } = 8;
    public int PoolCueMax { get; set; } = 8;
    public int PoolCueDelay { get; set; } = 500;
    public int PoolCueRamp { get; set; } = 900;

    public PoolProfile? PoolProfile { get; set; }
}
