using System;

namespace YPool.Data;

/// <summary>A ban or a mute: since when, for how long and why.</summary>
/// <param name="Type">Which of the two.</param>
/// <param name="Date">When it began.</param>
/// <param name="Minutes">How long it is for, or <see cref="ForGood"/>.</param>
/// <param name="Reason">What it is for.</param>
public sealed record BanSnapshot(BanType Type, DateTime Date, long Minutes, string Reason)
{
    /// <summary>In place of the minutes: it has no end.</summary>
    public const long ForGood = -1;

    public bool IsForGood => Minutes == ForGood;

    /// <summary>When it ends.</summary>
    public DateTime Until => IsForGood ? DateTime.MaxValue : Date.AddMinutes(Minutes);

    public bool HasEnded(DateTime now) => Until <= now;

    /// <summary>
    /// Whether <paramref name="next"/> takes this one's place, as a player has only one at a time. The one that goes on for longer
    /// stays, so that nobody gets out of a long one by earning a short one; of two that end together, a ban stays rather than a mute. Only
    /// a mute for good puts an end to a ban that isn't over: any other lasts a few minutes, and wouldn't keep them out.
    /// </summary>
    /// <param name="next">The new one.</param>
    /// <param name="isOrder">An admin has ordered it for this very player: it takes the place of another of its kind, however long that is.</param>
    public bool GivesWayTo(BanSnapshot next, bool isOrder) =>
        HasEnded(next.Date)
        || (isOrder && next.Type == Type)
        || (next.Until > Until && (next.Type >= Type || next.IsForGood))
        || (next.Until == Until && next.Type >= Type);
}
