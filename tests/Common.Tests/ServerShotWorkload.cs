using System;
using System.Security.Cryptography;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Tests;

/// <summary>
/// Shots played the way the server plays them (the default context, so the current settle timing, and a handler that
/// does nothing), made up from a seed: breaks, shots at balls with a cut, shots in any direction, soft and hard, with
/// and without spin; ball in hand placed where it's legal; groups chosen; new racks when a game ends. Every tick's
/// state, the hidden vector caches included, goes into a digest.
/// <para>The physics benchmark (tools/YPool.PhysicsBench) times this workload, and
/// <c>ServerPhysicsTests</c> pins its digest, so an optimisation is checked bit for bit on many more
/// shots than the golden traces have, in the server's own configuration.</para>
/// </summary>
public sealed class ServerShotWorkload
{
    /// <summary>A shot that hasn't stopped after this many ticks is cut short (none do).</summary>
    private const int MaxTicks = 20_000;

    private readonly Random _random;
    private readonly string _game;
    private readonly IncrementalHash? _digest;
    private readonly JavaDataWriter _state = new(16 * 80);
    private PoolGame _pool = null!;

    /// <param name="game"><c>8ball</c>, <c>9ball</c>, <c>training</c> or <c>9training</c>.</param>
    /// <param name="seed">Chooses the shots.</param>
    /// <param name="digest">Whether to digest every tick's state (the benchmark times the physics alone).</param>
    public ServerShotWorkload(string game, int seed, bool digest)
    {
        _game = game;
        _random = new Random(seed);
        _digest = digest ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
        NewGame();
    }

    /// <summary>Called after every tick of a shot (to watch the balls).</summary>
    public Action<PoolGame>? AfterShotTick { get; set; }

    /// <summary>The game being played.</summary>
    public PoolGame Pool => _pool;

    public int Shots { get; private set; }

    public int Ticks { get; private set; }

    public int Racks { get; private set; }

    /// <summary>Time spent in the shots' ticks (<see cref="System.Diagnostics.Stopwatch"/> ticks), for the benchmark.</summary>
    public long ShotTickTime { get; private set; }

    /// <summary>Ticks while nobody was shooting (aiming, placing the ball in hand).</summary>
    public int IdleTicks { get; private set; }

    /// <summary>The digest of everything so far (hex).</summary>
    public string Digest => Convert.ToHexStringLower(_digest!.GetCurrentHash());

    /// <summary>Plays <paramref name="shots"/> more shots.</summary>
    public void Play(int shots)
    {
        for (var i = 0; i < shots; i++)
        {
            PlayShot();
        }
    }

    private void NewGame()
    {
        // As the server's tables: a context of their own, the 9-ball rack shuffle seeded here so the run repeats.
        var shuffle = new Random(_random.Next());
        var context = new PoolContext(shuffle.NextDouble);
        _pool = new PoolGame(context);
        _pool.Initialize(Properties(_game), new NullPoolHandler(), 2);
        _pool.Setup();
        _pool.Running = true;
        _pool.Turn = 0;
        _pool.Phase = GamePhase.Aiming;
        Racks++;
    }

    private static System.Collections.Generic.Dictionary<string, string> Properties(string game)
    {
        var properties = new System.Collections.Generic.Dictionary<string, string>();

        if (game is "9ball" or "9training")
        {
            properties["nineBallGame"] = "1";
        }

        if (game is "training" or "9training")
        {
            properties["training"] = "1";
        }

        return properties;
    }

    private void PlayShot()
    {
        var pool = _pool;

        if (pool.Phase == GamePhase.ChoosingGroup)
        {
            pool.SelectGroup(pool.Turn, _random.Next(2) == 0 ? BallGroup.Solids : BallGroup.Stripes);
        }

        var cue = pool.Balls[0];

        if (cue.InSlot)
        {
            Idle(pool);
            PlaceCueBall(pool);
        }

        // The table ticks while the shooter aims, as on the server.
        Idle(pool);
        var (tip, english) = Aim(pool, cue);

        if (!pool.DoStrike(pool.Turn, 0, tip, english, new YIPoint(), -1))
        {
            // Can't shoot now (the rules want something else first): start again.
            NewGame();
            return;
        }

        Shots++;
        var ticks = 0;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();

        do
        {
            pool.Engine.HandleTimer(15);
            Ticks++;
            ticks++;
            AddState(pool);
            AfterShotTick?.Invoke(pool);
        }
        while (pool.Engine.MovingExist() && ticks < MaxTicks);

        ShotTickTime += System.Diagnostics.Stopwatch.GetTimestamp() - started;

        pool.DoNotifyTStat(pool.BuildShotResult(), false);
        AddRules(pool);

        if (!pool.Running)
        {
            NewGame();
        }
    }

    /// <summary>A few ticks with nothing to do (as many as the shooter takes to aim, roughly).</summary>
    private void Idle(PoolGame pool)
    {
        var ticks = _random.Next(4) == 0 ? 0 : _random.Next(1, 60);

        for (var i = 0; i < ticks; i++)
        {
            pool.Engine.HandleTimer(15);
            IdleTicks++;
            AddState(pool);
        }
    }

    /// <summary>Ball in hand: the first of some random spots the rules allow.</summary>
    private void PlaceCueBall(PoolGame pool)
    {
        for (var attempt = 0; attempt < 500; attempt++)
        {
            var x = Fixed.FromInt(30 + _random.Next(460));
            var y = Fixed.FromInt(20 + _random.Next(190));

            if (pool.DoUpdatePlacedBall(pool.Turn, 0, x, y))
            {
                return;
            }
        }
    }

    /// <summary>The cue tip and spin of the next shot.</summary>
    private (YIPoint Tip, YIPoint English) Aim(PoolGame pool, PoolBall cue)
    {
        double angle;
        var choice = _random.Next(10);

        if (choice < 7 && TargetBall(pool) is { } target)
        {
            // At a ball, cut by up to about 20 degrees either way.
            angle = Math.Atan2((target.Y - cue.Y).ToDouble(), (target.X - cue.X).ToDouble()) + (_random.NextDouble() - 0.5) * 0.7;
        }
        else
        {
            angle = _random.NextDouble() * Math.PI * 2;
        }

        // Power: the cue tip's distance beyond the ball, as the aimer sends it (a break is hard).
        var power = pool.IsFirstStrike() ? 60 + _random.NextDouble() * 60 : 2 + Math.Pow(_random.NextDouble(), 1.5) * 110;
        var reach = cue.Radius.ToDouble() + power;
        var tip = YIPoint.FromFloats((float)(cue.X.ToDouble() - Math.Cos(angle) * reach), (float)(cue.Y.ToDouble() - Math.Sin(angle) * reach));
        var english = new YIPoint();

        if (_random.Next(2) == 0)
        {
            var spinAngle = _random.NextDouble() * Math.PI * 2;
            var spinReach = _random.NextDouble() * cue.Radius.ToDouble() * 0.8;
            english = YIPoint.FromFloats((float)(Math.Cos(spinAngle) * spinReach), (float)(Math.Sin(spinAngle) * spinReach));
        }

        return (tip, english);
    }

    private PoolBall? TargetBall(PoolGame pool)
    {
        var onTable = 0;

        foreach (var ball in pool.Balls)
        {
            if (ball.Index != 0 && !ball.InSlot)
            {
                onTable++;
            }
        }

        if (onTable == 0)
        {
            return null;
        }

        var pick = _random.Next(onTable);

        foreach (var ball in pool.Balls)
        {
            if (ball.Index != 0 && !ball.InSlot && pick-- == 0)
            {
                return ball;
            }
        }

        return null;
    }

    private void AddState(PoolGame pool)
    {
        if (_digest is null)
        {
            return;
        }

        _state.Clear();
        _state.WriteInt(pool.Engine.IterateAreaCounter);
        _state.WriteBoolean(pool.Engine.Moving);

        foreach (var ball in pool.Balls)
        {
            _state.WriteInt(ball.X.Raw);
            _state.WriteInt(ball.Y.Raw);
            _state.WriteByte(ball.PocketIndex);
            _state.WriteBoolean(ball.Sliding);
            Write(ball.Velocity);
            Write(ball.Roll);
            Write(ball.SpinState);
            _state.WriteInt(ball.SpinState.Spin.Raw);
        }

        _digest.AppendData(_state.WrittenSpan);
    }

    private void Write(YIVector vector)
    {
        var (cos, sin, abs, flags) = vector.CacheState;
        _state.WriteInt(vector.X.Raw);
        _state.WriteInt(vector.Y.Raw);
        _state.WriteInt(cos);
        _state.WriteInt(sin);
        _state.WriteInt(abs);
        _state.WriteByte(flags);
    }

    private void AddRules(PoolGame pool)
    {
        if (_digest is null)
        {
            return;
        }

        _state.Clear();
        pool.Write(_state);
        _state.WriteInt((int)pool.Phase);
        _state.WriteInt(pool.Turn);
        _digest.AppendData(_state.WrittenSpan);
    }
}
