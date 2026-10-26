using System;
using System.Threading;
namespace YPool.Client.Tests;

/// <summary>
/// The UI thread's context, as Avalonia's dispatcher provides on the desktop: posted continuations (the login
/// request, the connection) run when the test pumps it.
/// </summary>
internal sealed class PumpedContext : SynchronizationContext
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<(SendOrPostCallback, object?)> _queue = new();

    public override void Post(SendOrPostCallback d, object? state) => _queue.Enqueue((d, state));

    public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException();

    public void Pump()
    {
        while (_queue.TryDequeue(out var item))
        {
            item.Item1(item.Item2);
        }
    }

    /// <summary>Runs <paramref name="body"/> with this context installed.</summary>
    public static void Run(Action<PumpedContext> body)
    {
        var context = new PumpedContext();
        var previous = Current;
        SetSynchronizationContext(context);

        try
        {
            body(context);
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }
}
