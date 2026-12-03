using System;
using System.Diagnostics;
using YPool.Server.Rooms;

namespace YPool.ProtocolBench;

/// <summary>One phase's costs, from when it was made to <see cref="Stop"/>.</summary>
internal sealed class Measurement
{
    private readonly GameLoop _loop;
    private readonly CountingTransportFactory _transports;
    private readonly long _startTimestamp = Stopwatch.GetTimestamp();
    private readonly TimeSpan _startBusy;
    private readonly long _startItems;
    private readonly TimeSpan _startProcessor;
    private readonly long _startReceived;
    private readonly long _startSent;
    private readonly long _startAllocated;
    private readonly long _startClients = ClientTimestamps;
    private TimeSpan _clients;
    private TimeSpan _wall;
    private TimeSpan _busy;
    private long _items;
    private TimeSpan _processor;
    private long _received;
    private long _sent;
    private long _allocated;

    public Measurement(string phase, GameLoop loop, CountingTransportFactory transports)
    {
        Phase = phase;
        _loop = loop;
        _transports = transports;
        _startBusy = loop.BusyTime;
        _startItems = loop.WorkCount;
        _startProcessor = Process.GetCurrentProcess().TotalProcessorTime;
        _startReceived = transports.Received;
        _startSent = transports.Sent;
        _startAllocated = GC.GetTotalAllocatedBytes(true);
    }

    /// <summary>Time the benchmark's thread spent in the clients' polls (their side of the work, all on that thread).</summary>
    public static long ClientTimestamps { get; set; }

    public string Phase { get; }

    public Measurement Stop()
    {
        _wall = Stopwatch.GetElapsedTime(_startTimestamp);
        _busy = _loop.BusyTime - _startBusy;
        _items = _loop.WorkCount - _startItems;
        _processor = Process.GetCurrentProcess().TotalProcessorTime - _startProcessor;
        _received = _transports.Received - _startReceived;
        _sent = _transports.Sent - _startSent;
        _allocated = GC.GetTotalAllocatedBytes(true) - _startAllocated;
        _clients = Stopwatch.GetElapsedTime(_startClients, ClientTimestamps);

        return this;
    }

    public override string ToString() => FormattableString.Invariant(
        $"| {Phase} | {_wall.TotalMilliseconds:F0} | {_busy.TotalMilliseconds:F1} | {_items} | {_processor.TotalMilliseconds:F0} | {_clients.TotalMilliseconds:F0} | {_received / 1024.0:F1} | {_sent / 1024.0:F1} | {_allocated / 1048576.0:F1} |");
}
