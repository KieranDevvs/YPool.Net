namespace YPool.Server.Rooms;

/// <summary>
/// A ring of the last <c>count</c> request times; a flood is
/// <c>count</c> requests within <c>interval</c>.
/// </summary>
public sealed class FloodRecord(int count, long intervalMilliseconds)
{
    // Created on the first request: a player has 20 records (about 20 KB), and most are never used.
    private long[]? _times;
    private int _position;
    private bool _wrapped;

    public static FloodRecord Chat() => new(60, 3000);

    public static FloodRecord Burst() => new(150, 2000);

    public static FloodRecord IdProperty() => new(300, 3000);

    /// <summary>For the rooms a connection opens: each can have a sign-in looked up in the database.</summary>
    public static FloodRecord Rooms() => new(60, 60_000);

    /// <summary>For what is written in the log.</summary>
    public static FloodRecord ErrorReports() => new(10, RequestLimits.Memory);

    /// <summary>Records a request at <paramref name="nowMilliseconds"/> and returns it.</summary>
    public long Log(long nowMilliseconds)
    {
        var times = _times ??= new long[count];
        times[_position++] = nowMilliseconds;

        if (!_wrapped && _position == times.Length)
        {
            _wrapped = true;
        }

        _position %= times.Length;

        return nowMilliseconds;
    }

    public bool IsFlood => _wrapped && _times is { } times
        && times[(times.Length + _position - 1) % times.Length] - times[_position] < intervalMilliseconds;

    public void Reset()
    {
        _position = 0;
        _wrapped = false;
    }
}
