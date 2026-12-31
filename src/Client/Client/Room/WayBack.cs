using System;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>
/// The way back into the room while we are out of it: tries by itself, more and more slowly, where that can help. The button next to the
/// status line, which is there for as long as we are out, tries at once.
/// </summary>
/// <param name="statusLine">Where the button goes, right of the status.</param>
/// <param name="button">The button.</param>
internal sealed class WayBack(YahooControl statusLine, YahooButton button)
{
    private const long Never = long.MaxValue;

    /// <summary>After this long in the room, in milliseconds, the next time we lose it is a new matter.</summary>
    private const long Settled = 60_000;

    /// <summary>The seconds before each try. The last goes on for ever.</summary>
    private static readonly int[] Waits = [0, 1, 2, 5, 10, 20, 30];

    private long _now;
    private long _closedAt;
    private long _next = Never;
    private int _tries;

    public YahooButton Button => button;

    /// <summary>We are out of the room, and the button is there.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>We are out of the room (still, or again).</summary>
    /// <param name="byItself">Trying again may help. Otherwise it is up to the player.</param>
    public void Open(bool byItself)
    {
        if (!IsOpen)
        {
            IsOpen = true;
            statusLine.Add(button, 1, 1, 1, 0);

            if (_now - _closedAt >= Settled)
            {
                _tries = 0;
            }
        }

        _next = byItself ? _now + (Waits[Math.Min(_tries++, Waits.Length - 1)] * 1000L) : Never;
    }

    /// <summary>The player tries. If that fails, trying by itself starts over.</summary>
    public void StartOver()
    {
        _next = Never;
        _tries = 1;
    }

    /// <summary>We are in the room.</summary>
    public void Close()
    {
        _next = Never;
        _closedAt = _now;

        if (IsOpen)
        {
            IsOpen = false;
            statusLine.Remove(button);
        }
    }

    /// <summary>Whether it is time to try again. True once for each time.</summary>
    public bool IsDue(long now)
    {
        _now = now;

        if (now < _next)
        {
            return false;
        }

        _next = Never;

        return true;
    }
}
