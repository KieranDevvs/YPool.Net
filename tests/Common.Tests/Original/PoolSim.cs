using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using YPool.Common.Protocol.Wire;
using YPool.Original.Numerics;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Original;

/// <summary>
/// C# counterpart of the reference harness's simulator: builds games exactly as the harness (and the
/// server) does and serialises state in the same canonical formats (see baselines/README.md).
/// </summary>
internal sealed class PoolSim
{
    /// <summary>One context per scenario, like one process per scenario in the reference runner.</summary>
    private PoolContext _context = new() { LegacySettleTiming = true, LegacyOverlapPassThrough = true, LegacyRailTiming = true, LegacyOutOfBoundsFix = true, LegacyCushionBounce = true, LegacySettleSeparation = true, LegacyPocketSweep = true, LegacyCushionCrossing = true, LegacyTouchingPassThrough = true, LegacySpinTransfer = true, LegacyCushionEnds = true, LegacyPocketBoxes = true, LegacyPocketArea = true, LegacyHintRoll = true, LegacySlideCrawl = true, LegacyExactRack = true, LegacyBreakPower = true }; // compared with the original

    private Dictionary<string, string> _props = [];

    public PoolGame Pool { get; private set; } = null!;

    /// <summary>The handler each new game gets (by default one that does nothing).</summary>
    public Func<IPoolHandler> Handlers { get; init; } = () => new NullPoolHandler();

    public static Dictionary<string, string> Properties(string game)
    {
        var props = new Dictionary<string, string>();

        if (game is "9ball" or "9training")
        {
            props["nineBallGame"] = "1";
        }

        if (game is "training" or "9training")
        {
            props["training"] = "1";
        }

        return props;
    }

    /// <summary>
    /// Continues in a brand-new game on a brand-new context, restored from <paramref name="snapshot"/> (or from its
    /// named form). Only the context's random source carries over (it isn't part of the snapshot).
    /// </summary>
    public void ContinueInFreshGame(PoolSnapshot snapshot, bool viaNamedValues)
    {
        var random = _context.MathRandom;
        var context = new PoolContext(() => 0.0) { LegacySettleTiming = true, LegacyOverlapPassThrough = true, LegacyRailTiming = true, LegacyOutOfBoundsFix = true, LegacyCushionBounce = true, LegacySettleSeparation = true, LegacyPocketSweep = true, LegacyCushionCrossing = true, LegacyTouchingPassThrough = true, LegacySpinTransfer = true, LegacyCushionEnds = true, LegacyPocketBoxes = true, LegacyPocketArea = true, LegacyHintRoll = true, LegacySlideCrawl = true, LegacyExactRack = true, LegacyBreakPower = true };
        var pool = new PoolGame(context);
        pool.Initialize(_props, Handlers(), 2);
        pool.Setup();
        pool.Engine.LogMessages = false;

        if (viaNamedValues)
        {
            var scratch = new PoolGame(new PoolContext(() => 0.0) { LegacySettleTiming = true, LegacyOverlapPassThrough = true, LegacyRailTiming = true, LegacyOutOfBoundsFix = true, LegacyCushionBounce = true, LegacySettleSeparation = true, LegacyPocketSweep = true, LegacyCushionCrossing = true, LegacyTouchingPassThrough = true, LegacySpinTransfer = true, LegacyCushionEnds = true, LegacyPocketBoxes = true, LegacyPocketArea = true, LegacyHintRoll = true, LegacySlideCrawl = true, LegacyExactRack = true, LegacyBreakPower = true });
            scratch.Initialize(_props, new NullPoolHandler(), 2);
            scratch.Setup();
            snapshot.RestoreInto(scratch);
            var named = PoolSnapshot.Describe(scratch).ToDictionary(pair => pair.Key, pair => pair.Value);
            PoolSnapshot.Restore(pool, named);
        }
        else
        {
            PoolSnapshot.FromBytes(snapshot.Bytes).RestoreInto(pool);
        }

        context.MathRandom = random;
        _context = context;
        Pool = pool;
    }

    public void NewGame(string game)
    {
        var props = Properties(game);
        _props = props;
        // The reference harness replaces the 9-ball shuffle with the 48-bit LCG seeded with 0x9BA11, fresh per game.
        _context.MathRandom = new Lcg48Random(0x9BA11L).NextDouble;
        Pool = new PoolGame(_context);
        Pool.Initialize(props, Handlers(), 2);
        Pool.Setup();
        Pool.Running = true;
        Pool.Turn = 0;
        Pool.Phase = GamePhase.Aiming;
        Pool.Engine.LogMessages = false;
    }

    public bool Strike(int turn, int index, YIPoint cue, YIPoint english, YIPoint firstContact, int hintBall)
    {
        Pool.Engine.ResetLog();
        return Pool.DoStrike(turn, index, cue, english, firstContact, hintBall);
    }

    public void Tick() => Pool.Engine.HandleTimer(15L);

    public bool Moving() => Pool.Engine.MovingExist();

    public void ApplyRules() => Pool.DoNotifyTStat(Pool.BuildShotResult(), false);

    public byte[] StateBytes()
    {
        var writer = new JavaDataWriter(Pool.Balls.Length * 80);

        foreach (var ball in Pool.Balls)
        {
            writer.WriteInt(ball.X.Raw);
            writer.WriteInt(ball.Y.Raw);
            writer.WriteByte(ball.PocketIndex);
            writer.WriteInt(ball.Velocity.X.Raw);
            writer.WriteInt(ball.Velocity.Y.Raw);
            writer.WriteInt(ball.Roll.X.Raw);
            writer.WriteInt(ball.Roll.Y.Raw);
            writer.WriteInt(ball.SpinState.X.Raw);
            writer.WriteInt(ball.SpinState.Y.Raw);
            writer.WriteInt(ball.SpinState.Spin.Raw);
            WriteCache(writer, ball.Velocity);
            WriteCache(writer, ball.Roll);
            WriteCache(writer, ball.SpinState);
            writer.WriteBoolean(ball.Sliding);
        }

        return writer.ToArray();
    }

    private static void WriteCache(JavaDataWriter writer, YIVector vector)
    {
        var (cos, sin, abs, flags) = vector.CacheState;
        writer.WriteInt(cos);
        writer.WriteInt(sin);
        writer.WriteInt(abs);
        writer.WriteByte(flags);
    }

    private static string Cache(YIVector vector)
    {
        var (cos, sin, abs, flags) = vector.CacheState;
        return string.Create(CultureInfo.InvariantCulture, $"{cos:x8}/{sin:x8}/{abs:x8}/{flags}");
    }

    public string BallState(int ballIndex) => BallStateOf(Pool, ballIndex);

    public static string StateLineOf(PoolGame game) => string.Join(' ', Enumerable.Range(0, game.Balls.Length).Select(ballIndex => BallStateOf(game, ballIndex)));

    public static string BallStateOf(PoolGame game, int ballIndex)
    {
        var ball = game.Balls[ballIndex];
        return string.Create(CultureInfo.InvariantCulture,
            $"{ballIndex}:{ball.X:x8},{ball.Y:x8},{ball.PocketIndex},{ball.Velocity.X:x8},{ball.Velocity.Y:x8},{ball.Roll.X:x8},{ball.Roll.Y:x8},{ball.SpinState.X:x8},{ball.SpinState.Y:x8},{ball.SpinState.Spin:x8},{(ball.Sliding ? 1 : 0)},{Cache(ball.Velocity)},{Cache(ball.Roll)},{Cache(ball.SpinState)}");
    }

    public string StateLine() => string.Join(' ', Enumerable.Range(0, Pool.Balls.Length).Select(BallState));

    private static string FormatBoolean(bool value) => value ? "true" : "false";

    public string RulesLine()
    {
        var game = Pool;
        var builder = new StringBuilder();
        builder.Append(CultureInfo.InvariantCulture,
            $"running={FormatBoolean(game.Running)} turn={game.Turn} turnNum={game.TurnNumber} state={(int)game.Phase} type0={(int)game.Group0} type1={(int)game.Group1} aimInit={FormatBoolean(game.InitialAimState)} slot={game.SelectedSlotIndex} turnChanged={FormatBoolean(game.Rules.IsTurnChanged)} firstColl={(game.FirstCollidedBall is null ? -1 : game.FirstCollidedBall.Index)} sideColl={FormatBoolean(game.SideCollided)} pocketed=[");
        builder.Append(string.Join(',', game.TurnPocketed.Select(ball => ball.Index)));
        builder.Append(']');

        return builder.ToString();
    }
}
