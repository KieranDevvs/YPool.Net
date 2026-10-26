using System;

namespace YPool.Data;

/// <summary>A pool ban or mute (legacy table <c>pool_ignoreds</c>).</summary>
public sealed class PoolBan
{
    public string Name { get; set; } = "";

    public DateTime BanDate { get; set; }

    public BanType BanType { get; set; }

    /// <summary>Duration in minutes; -1 = forever.</summary>
    public long BanMinutes { get; set; }

    public string Reason { get; set; } = "";

    public string Admin { get; set; } = "";

    public string Ip { get; set; } = "0.0.0.0";
}
