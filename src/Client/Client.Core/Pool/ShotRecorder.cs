using System;
using System.Collections.Generic;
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
    /// The default window: 1,000 shots. A capture is about 5 KB (two complete game states of about 2 KB each, plus the
    /// shot and its outcomes), so a full window is about 5 MB.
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

    internal void Attach(PoolTableClient table)
    {
        table.Pool.BeforeStrike = strike => OnStrike(table, strike);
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

    /// <summary>A ball was placed (ball in hand), or the rack reset (<paramref name="ball"/> -1): an expected move.</summary>
    internal void OnBallPlaced(PoolTableClient table, int ball)
    {
        var placed = RecordingAt(table).Placed;

        if (ball < 0)
        {
            for (var i = 0; i < table.Pool.Balls.Length; i++)
            {
                placed.Add(i);
            }
        }
        else
        {
            placed.Add(ball);
        }
    }

    internal static BallPosition PositionOf(PoolBall ball) => new(ball.Index, ball.X, ball.Y, ball.PocketIndex);

    private static List<string> MovedSince(BallPosition[] last, PoolGame game, HashSet<int> placed)
    {
        var moved = new List<string>();

        foreach (var was in last)
        {
            if (was.Index >= game.Balls.Length || placed.Contains(was.Index))
            {
                continue;
            }

            var ball = game.Balls[was.Index];
            var now = PositionOf(ball);

            if (now == was || (was.Slot >= 0 && now.Slot >= 0))
            {
                continue;
            }

            moved.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"ball {ball.Index} moved {ShotOutcome.Distance(was, now):0.###} px, from {was} to {now}"));
        }

        return moved;
    }

    private void OnStrike(PoolTableClient table, StrikeInfo strike)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            var game = table.Pool;
            var capture = new ShotCapture(NextNumber(), DateTime.UtcNow, table.Number,
                new Dictionary<string, string>(table.Info.Properties), table.Seats.Length, strike, PoolSnapshot.Capture(game),
                ShotReplay.RulesSummary(game))
            {
                Shooter = strike.Turn >= 0 && strike.Turn < table.Seats.Length ? table.Seats[strike.Turn]?.Name : null,
                Mine = strike.Turn == table.MySeat,
                Requested = strike.Turn == table.MySeat ? table.PendingShotRequest : null,
                SmoothMotion = SmoothMotion?.Invoke() ?? false,
            };

            var recording = RecordingAt(table);

            if (recording.LastResult is { } last)
            {
                capture.MovedSinceLastResult = MovedSince(last, game, recording.Placed);
            }

            recording.Placed.Clear();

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
    internal void OnStopped(PoolTableClient table, ShotResult result)
    {
        if (!_tables.TryGetValue(table, out var recording) || recording.TakeAwaitingLocal() is not { } capture)
        {
            return;
        }

        try
        {
            capture.Local = ShotOutcome.From(result);
            capture.LocalTicks = recording.TicksSinceStrike(table.EngineStep);
            capture.After = PoolSnapshot.Capture(table.Pool);
            Changed?.Invoke();
        }
        catch (Exception exception)
        {
            Failed?.Invoke($"Shot recorder: could not record a shot's outcome: {exception.Message}");
        }
    }

    /// <summary>The server's result arrived (<paramref name="outcome"/>), and was applied.</summary>
    internal void OnServerResult(PoolTableClient table, ShotOutcome outcome)
    {
        if (!_tables.TryGetValue(table, out var recording) || recording.AwaitingServer is not { } capture)
        {
            return;
        }

        recording.AwaitingServer = null;
        capture.Server = outcome;
        // Where the balls are once the result and the rules (re-spots) have been applied: they should stay there.
        var balls = table.Pool.Balls;
        var positions = new BallPosition[balls.Length];

        for (var i = 0; i < balls.Length; i++)
        {
            positions[i] = PositionOf(balls[i]);
        }

        recording.LastResult = positions;
        recording.Placed.Clear();

        if (recording.TakeAwaitingLocal() is not null)
        {
            // Applying the server's result stops this client's balls where the server's ended: the local
            // simulation was cut short after this many steps.
            capture.ServerBeforeLocalStop = true;
            capture.LocalTicks = recording.TicksSinceStrike(table.EngineStep);
        }

        capture.RulesAfter = ShotReplay.RulesSummary(table.Pool);
        Changed?.Invoke();
    }

    /// <summary>The game state was reloaded (or the table closed): a shot in progress won't finish here.</summary>
    internal void OnStateReloaded(PoolTableClient table)
    {
        if (!_tables.TryGetValue(table, out var recording))
        {
            return;
        }

        recording.AwaitingServer = null;
        recording.LastResult = null;
        recording.Placed.Clear();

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

        /// <summary>Balls placed since the last strike or result (expected moves).</summary>
        public readonly HashSet<int> Placed = [];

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
