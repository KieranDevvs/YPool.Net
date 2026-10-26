using System.Collections.Generic;

namespace YPool.Client.Toolkit;

/// <summary><c>y.utils.ProcessPool</c>: work queued now, run in order by <see cref="Process"/>.</summary>
public sealed class ProcessPool
{
    private List<(IProcessHandler Handler, int Code, object? Obj)> _pending = [];
    private bool _stopped;

    public void Add(IProcessHandler handler, int code, object? obj) => _pending.Add((handler, code, obj));

    public void Process()
    {
        if (_stopped)
        {
            return;
        }

        var list = _pending;
        _pending = [];

        foreach (var (handler, code, obj) in list)
        {
            handler.Process(code, obj);
        }
    }

    public void Stop() => _stopped = true;
}
