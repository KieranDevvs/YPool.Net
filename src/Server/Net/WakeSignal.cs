using System.Threading;
using System.Threading.Tasks;

namespace YPool.Server.Net;

/// <summary>
/// Wakes one waiting loop when there is work. Setting an already-set signal costs a single atomic exchange (a
/// broadcast queues many messages before the writer wakes, and only the first needs to wake it). The waiter clears it
/// before taking the work, so work queued while it runs sets it again.
/// </summary>
internal sealed class WakeSignal
{
    private readonly SemaphoreSlim _wake = new(0);
    private int _set;
    private volatile bool _completed;

    public void Set()
    {
        if (Interlocked.Exchange(ref _set, 1) == 0)
        {
            _wake.Release();
        }
    }

    /// <summary>No more work: wakes the waiter for the last time.</summary>
    public void Complete()
    {
        _completed = true;
        _wake.Release();
    }

    /// <summary>Waits until set (and clears it); false once completed (with nothing left to wait for).</summary>
    public async ValueTask<bool> WaitAsync(CancellationToken cancellationToken)
    {
        await _wake.WaitAsync(cancellationToken);
        Volatile.Write(ref _set, 0);

        return !_completed;
    }
}
