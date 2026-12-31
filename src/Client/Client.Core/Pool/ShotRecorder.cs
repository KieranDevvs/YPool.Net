using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YPool.Common.Pool;

namespace YPool.Client.Core.Room;

/// <summary>
/// Records every shot at every table this client is at, as <see cref="ShotCapture"/>s in a sliding window: once
/// <see cref="Capacity"/> is reached, each new shot drops the oldest. Set on <see cref="ClientOptions.ShotRecorder"/>
/// to use; everything runs on the client's own thread (<see cref="GameClient.Poll"/>).
/// </summary>
public sealed class ShotRecorder
{
    /// <summary>
    /// The default window: 1,000 shots. A capture is about 3.5 KB (the table before the shot, 2.8 KB, and the shot and
    /// its outcomes), so a full window is about 3.5 MB.
    /// </summary>
    public const int DefaultCapacity = 1000;

    private readonly List<ShotCapture> _captures = [];
    private readonly Dictionary<PoolTableClient, TableRecording> _tables = [];
    private long _next = 1;

    public ShotRecorder(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
    }

    /// <summary>Recording on or off (shots already recorded are kept).</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            EnabledChanged?.Invoke(value);
        }
    }

    private bool _enabled = true;

    /// <summary><see cref="Enabled"/> changed (so the host can save the setting).</summary>
    public event Action<bool>? EnabledChanged;

    public int Capacity { get; }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<ShotCapture> Captures => _captures;

    /// <summary>The place of a shot in <see cref="Captures"/>, or -1 if it has been dropped.</summary>
    public int IndexOf(ShotCapture capture) => _captures.FindIndex(other => ReferenceEquals(other, capture));

    /// <summary>Approximate memory held by the captures, in bytes.</summary>
    public long SizeBytes
    {
        get
        {
            long size = 0;

            foreach (var capture in _captures)
            {
                size += capture.SizeBytes;
            }

            return size;
        }
    }

    /// <summary>Whether smooth motion is on (the UI's setting, recorded with each shot).</summary>
    public Func<bool>? SmoothMotion { get; set; }

    /// <summary>A capture was added, dropped or completed (local or server result), or the list was cleared.</summary>
    public event Action? Changed;

    /// <summary>A capture could not be taken (the client carries on; the message says why).</summary>
    public event Action<string>? Failed;

    public void Clear()
    {
        _captures.Clear();
        _tables.Clear();
        Changed?.Invoke();
    }

    /// <summary>Adds captures read from a file (numbered after the ones already here).</summary>
    public void AddRange(IEnumerable<ShotCapture> captures)
    {
        foreach (var capture in captures)
        {
            Push(capture);
        }

        Changed?.Invoke();
    }

    internal long NextNumber() => _next++;

    private void Push(ShotCapture capture)
    {
        _captures.Add(capture);

        while (_captures.Count > Capacity)
        {
            _captures.RemoveAt(0);
        }
    }

    internal void Detach(PoolTableClient table) => _tables.Remove(table);

    private TableRecording RecordingAt(PoolTableClient table)
    {
        if (!_tables.TryGetValue(table, out var recording))
        {
            _tables[table] = recording = new TableRecording();
        }

        return recording;
    }

    private static List<string> MovedSince(BallPosition[] last, ShownGame game)
    {
        var moved = new List<string>();

        foreach (var (was, now) in last.Zip(BallPosition.AllOf(game)))
        {
            if (!now.IsAt(was))
            {
                moved.Add(string.Create(CultureInfo.InvariantCulture, $"ball {now.Index} moved {now.DistanceTo(was):0.###} px, from {was} to {now}"));
            }
        }

        return moved;
    }

    /// <summary>A strike is about to be played.</summary>
    internal void OnStrike(PoolTableClient table, StrikeInfo strike)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            var capture = new ShotCapture(NextNumber(), DateTime.UtcNow, table.Number, table.Pool.Save(), strike)
            {
                Shooter = strike.Turn >= 0 && strike.Turn < table.Seats.Length ? table.Seats[strike.Turn]?.Name : null,
                Mine = strike.Turn == table.MySeat,
                SmoothMotion = SmoothMotion?.Invoke() ?? false,
            };

            var recording = RecordingAt(table);

            if (recording.LastResult is { } last)
            {
                capture.MovedSinceLastResult = MovedSince(last, table.Pool);
            }

            if (recording.TakeAwaitingLocal() is { } unfinished)
            {
                unfinished.Interrupted = true;
            }

            recording.AwaitingLocal = capture;
            recording.AwaitingServer = capture;
            recording.StrikeStep = table.EngineStep;
            Push(capture);
            Changed?.Invoke();
        }
        catch (Exception exception)
        {
            Failed?.Invoke($"Shot recorder: could not capture a shot: {exception.Message}");
        }
    }

    /// <summary>The table's balls stopped: this client's own outcome.</summary>
    internal void OnStopped(PoolTableClient table)
    {
        if (!_tables.TryGetValue(table, out var recording) || recording.TakeAwaitingLocal() is not { } capture)
        {
            return;
        }

        capture.Local = ShotOutcome.Of(table.Pool);
        capture.PutBack = capture.Before.Judge(capture.Strike, table.Pool.Engine.Now).Respot;
        capture.LocalTicks = recording.TicksSinceStrike(table.EngineStep);
        Changed?.Invoke();
    }

    /// <summary>The balls are where the server has them after a shot.</summary>
    internal void OnServerResult(PoolTableClient table)
    {
        if (!_tables.TryGetValue(table, out var recording) || recording.AwaitingServer is not { } capture)
        {
            return;
        }

        recording.AwaitingServer = null;
        recording.LastResult = BallPosition.AllOf(table.Pool);
        capture.Server = recording.LastResult;

        if (recording.TakeAwaitingLocal() is not null)
        {
            // Applying the server's result stops this client's balls where the server's ended: the local
            // simulation was cut short after this many steps.
            capture.ServerBeforeLocalStop = true;
            capture.LocalTicks = recording.TicksSinceStrike(table.EngineStep);
        }

        capture.RulesAfter = ShotReplay.Describe(table.Pool.Rules);
        Changed?.Invoke();
    }

    /// <summary>The balls are where the server says, there and then: a shot in progress won't finish here.</summary>
    internal void OnBallsTaken(PoolTableClient table)
    {
        if (!_tables.TryGetValue(table, out var recording))
        {
            return;
        }

        recording.AwaitingServer = null;
        recording.LastResult = BallPosition.AllOf(table.Pool);

        if (recording.TakeAwaitingLocal() is { } capture)
        {
            capture.Interrupted = true;
            Changed?.Invoke();
        }
    }

    /// <summary>What is being recorded at one table (before, these were five dictionaries kept in step by hand).</summary>
    private sealed class TableRecording
    {
        // The capture still waiting for this client's balls to stop, and for the server's result. Watchers often
        // get the server's result before their own simulation has finished.
        public ShotCapture? AwaitingLocal;
        public ShotCapture? AwaitingServer;

        /// <summary>The engine step of the last strike.</summary>
        public long? StrikeStep;

        /// <summary>Where the balls were after the last server result (they should stay there until the next strike).</summary>
        public BallPosition[]? LastResult;

        /// <summary>Takes the capture waiting for the local outcome, if any.</summary>
        public ShotCapture? TakeAwaitingLocal()
        {
            var capture = AwaitingLocal;
            AwaitingLocal = null;

            return capture;
        }

        /// <summary>Steps since the last strike (0 without one).</summary>
        public int TicksSinceStrike(long engineStep) => (int)(engineStep - (StrikeStep ?? engineStep));
    }
}
