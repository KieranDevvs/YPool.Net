using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace YPool.Server.Net;

/// <summary>
/// Wakes one waiting loop when there is work, without allocating. Setting an already-set signal costs a single atomic
/// exchange (a broadcast queues many messages before the writer wakes, and only the first needs to wake it). The
/// waiter clears it as it wakes, before taking the work, so work queued while it runs sets it again.
/// </summary>
internal sealed class WakeSignal
{
    // A channel's reader waits without allocating (its value tasks are pooled).
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true, SingleWriter = false });

    private int _set;

    public void Set()
    {
        if (Interlocked.Exchange(ref _set, 1) == 0)
        {
            _wake.Writer.TryWrite(true);
        }
    }

    /// <summary>No more work: the waiter's next wait returns false.</summary>
    public void Complete() => _wake.Writer.TryComplete();

    /// <summary>Waits until set (and clears it); false once completed. Ends only by completion: a cancellable wait would allocate.</summary>
    public async ValueTask<bool> WaitAsync()
    {
        if (!await _wake.Reader.WaitToReadAsync(CancellationToken.None))
        {
            return false;
        }

        _wake.Reader.TryRead(out _);
        Volatile.Write(ref _set, 0);

        return true;
    }
}
