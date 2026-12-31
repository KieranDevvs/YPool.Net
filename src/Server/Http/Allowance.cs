using System;
using System.Collections.Generic;
using System.Linq;

namespace YPool.Server.Http;

/// <summary>So many of something for each key, which come back evenly over a time. Not thread-safe.</summary>
/// <param name="most">How many there are; 0 for no limit.</param>
/// <param name="over">How long it takes until all of them are back.</param>
internal sealed class Allowance<TKey>(int most, TimeSpan over)
    where TKey : notnull
{
    private readonly Dictionary<TKey, (double Used, TimeSpan At)> _used = [];
    private TimeSpan _forgetAt;

    /// <summary>How many keys are remembered.</summary>
    public int Remembered => _used.Count;

    /// <summary>How long until there is one to take: zero if there is one now.</summary>
    public TimeSpan Wait(TKey key, TimeSpan now)
    {
        var missing = UsedOf(key, now) - (most - 1);

        return most <= 0 || missing <= 0 ? TimeSpan.Zero : over * (missing / most);
    }

    public void Take(TKey key, TimeSpan now)
    {
        if (most > 0)
        {
            Forget(now);
            _used[key] = (UsedOf(key, now) + 1, now);
        }
    }

    public void GiveBack(TKey key, TimeSpan now)
    {
        if (_used.ContainsKey(key))
        {
            _used[key] = (Math.Max(0, UsedOf(key, now) - 1), now);
        }
    }

    /// <summary>All of them are there again.</summary>
    public void Renew(TKey key) => _used.Remove(key);

    private double UsedOf(TKey key, TimeSpan now) =>
        _used.TryGetValue(key, out var used) ? Math.Max(0, used.Used - (most * ((now - used.At) / over))) : 0;

    /// <summary>Now and then: whoever has all of theirs is as good as new.</summary>
    private void Forget(TimeSpan now)
    {
        if (now < _forgetAt)
        {
            return;
        }

        _forgetAt = now + TimeSpan.FromMinutes(1);

        foreach (var key in _used.Keys.Where(key => UsedOf(key, now) <= 0).ToList())
        {
            _used.Remove(key);
        }
    }
}
