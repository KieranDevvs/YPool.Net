using System;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>A ban or mute in force (legacy <c>IgnoredEntry</c>).</summary>
public sealed record BanEntry(string Name, BanType Type, DateTime Date, long Minutes, string Reason)
{
    public bool IsForever => Minutes == -1;

    public DateTime Until => Date.AddMinutes(Minutes);
}
