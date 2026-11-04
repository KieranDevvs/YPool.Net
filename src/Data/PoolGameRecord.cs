using System;

namespace YPool.Data;

/// <summary>A finished rated game (legacy table <c>pool_games</c>). Blob formats follow the original server.</summary>
public sealed class PoolGameRecord
{
    public long Id { get; set; }

    public DateTime PlayedAt { get; set; }

    /// <summary>short count + UTF names.</summary>
    public byte[]? Players { get; set; }

    /// <summary>short count + int ratings.</summary>
    public byte[]? OldRatings { get; set; }

    /// <summary>short count + int ratings.</summary>
    public byte[]? NewRatings { get; set; }

    public byte[]? GameData { get; set; }

    /// <summary><c>1 &lt;&lt; gameId</c> (0 = 8-ball, 1 = 9-ball, 2 = training).</summary>
    public long Flags { get; set; }

    /// <summary>Per seat, big-endian int: 1 = won, 2 = lost, other = draw.</summary>
    public byte[]? Result { get; set; }
}
