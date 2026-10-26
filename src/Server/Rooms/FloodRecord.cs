namespace YPool.Server.Rooms;

/// <summary>
/// Port of <c>server.yutils.FloodRecord</c>: a ring of the last <c>count</c> request times; a flood is
/// <c>count</c> requests within <c>interval</c>.
/// </summary>
public sealed class FloodRecord(int count, long intervalMilliseconds)
{
    private readonly long[] _times = new long[count];
    private int _position;
    private bool _wrapped;

    public static FloodRecord Chat() => new(60, 3000);

    public static FloodRecord Burst() => new(150, 2000);

    public static FloodRecord IdProperty() => new(300, 3000);

    /// <summary>Records a request at <paramref name="nowMilliseconds"/> and returns it.</summary>
    public long Log(long nowMilliseconds)
    {
        _times[_position++] = nowMilliseconds;

        if (!_wrapped && _position == _times.Length)
        {
            _wrapped = true;
        }

        _position %= _times.Length;

        return nowMilliseconds;
    }

    public bool IsFlood => _wrapped && _times[(_times.Length + _position - 1) % _times.Length] - _times[_position] < intervalMilliseconds;

    public void Reset()
    {
        _position = 0;
        _wrapped = false;
    }
}
