using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Tests;

/// <summary>
/// Shots played the way the server plays them (<see cref="PlayedGame"/>), made up from a seed: breaks, shots at balls with a cut, shots in
/// any direction, soft and hard, with and without spin; ball in hand placed where it's legal; groups chosen; a new game when one ends.
/// Every tick's state goes into a digest.
/// <para>The physics benchmark (tools/YPool.PhysicsBench) times this workload, and
/// <c>ServerPhysicsTests</c> pins its digest, so an optimisation is checked bit for bit on many more
/// shots than the golden traces have, in the server's own configuration.</para>
/// </summary>
public sealed class ServerShotWorkload
{
    /// <summary>A shot that hasn't stopped after this many ticks is cut short (none do).</summary>
    private const int MaxTicks = 20_000;

    /// <summary>How far off the ball's centre a player can strike it, in pixels.</summary>
    private const double FurthestSpin = 6.5;

    private const double BallRadius = 10;

    private readonly Random _random;
    private readonly IncrementalHash? _digest;
    private readonly JavaDataWriter _state = new(16 * 80);

    /// <param name="game"><c>8ball</c>, <c>9ball</c>, <c>training</c> or <c>9training</c>.</param>
    /// <param name="seed">Chooses the shots.</param>
    /// <param name="digest">Whether to digest every tick's state (the benchmark times the physics alone).</param>
    public ServerShotWorkload(string game, int seed, bool digest)
    {
        _random = new Random(seed);
        _digest = digest ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
        Game = new PlayedGame(PlayedGame.SettingsOf(game), _random.Next);
        NewGame();
    }

    /// <summary>Called as a shot is struck: the balls just before it, and the tip and the spin.</summary>
    public Action<TableBalls, Vec, Vec>? Struck { get; set; }

    /// <summary>Called after every tick of a shot (to watch the balls).</summary>
    public Action? AfterShotTick { get; set; }

    /// <summary>The game being played.</summary>
    public PlayedGame Game { get; }

    public int Shots { get; private set; }

    public int Ticks { get; private set; }

    public int Racks { get; private set; }

    /// <summary>Time spent in the shots' ticks (<see cref="Stopwatch"/> ticks), for the benchmark.</summary>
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
        Game.Start();
        Racks++;
    }

    private void PlayShot()
    {
        if (Game.Rules.Phase == RulesPhase.ChoosingGroup)
        {
            Game.Do(Game.Rules.Turn, TableCommandKind.ChooseGroup, (int)(_random.Next(2) == 0 ? BallGroup.Solids : BallGroup.Stripes));
        }

        // The table ticks while the shooter aims, as on the server.
        Idle();

        if (!Table.IsInPlay(Game.Balls.Balls[PoolRules.CueBall]) || (Game.Rules.BallInHand && _random.Next(2) == 0))
        {
            PlaceCueBall();
            Idle();
        }

        var (tip, spin) = Aim();
        var before = Game.Balls;

        if (!Game.Strike(PoolRules.CueBall, tip, spin))
        {
            throw new InvalidOperationException("the shot was refused");
        }

        Struck?.Invoke(before, tip, spin);
        Shots++;
        var goesOn = true;
        var started = Stopwatch.GetTimestamp();

        for (var tick = 0; goesOn && tick < MaxTicks; tick++)
        {
            goesOn = Game.Tick();
            Ticks++;
            AddState();
            AfterShotTick?.Invoke();
        }

        ShotTickTime += Stopwatch.GetTimestamp() - started;
        AddRules();

        if (Game.Rules.Phase == RulesPhase.Over)
        {
            NewGame();
        }
    }

    /// <summary>A few ticks with nothing to do (as many as the shooter takes to aim, roughly).</summary>
    private void Idle()
    {
        var ticks = _random.Next(4) == 0 ? 0 : _random.Next(1, 60);

        for (var i = 0; i < ticks; i++)
        {
            Game.Tick();
            IdleTicks++;
            AddState();
        }
    }

    /// <summary>Ball in hand: the first of some random spots the rules allow.</summary>
    private void PlaceCueBall()
    {
        for (var attempt = 0; attempt < 500; attempt++)
        {
            if (Game.Place(PoolRules.CueBall, Fixed.FromInt(30 + _random.Next(460)), Fixed.FromInt(20 + _random.Next(190))))
            {
                return;
            }
        }
    }

    /// <summary>The cue tip and spin of the next shot.</summary>
    private (Vec Tip, Vec Spin) Aim()
    {
        double angle;
        var cue = Game.Balls.Balls[PoolRules.CueBall].Place;
        var choice = _random.Next(10);

        if (choice < 7 && Target() is { } target)
        {
            // At a ball, cut by up to about 20 degrees either way.
            angle = Math.Atan2(target.Y - cue.Y, target.X - cue.X) + (_random.NextDouble() - 0.5) * 0.7;
        }
        else
        {
            angle = _random.NextDouble() * Math.PI * 2;
        }

        // Power: the cue tip's distance beyond the ball, as the aimer sends it (a break is hard).
        var isBreak = BetweenShots.IsUntouched(Game.Balls.Balls, Game.Balls.Racked, PoolRules.CueBall);
        var power = isBreak ? 60 + _random.NextDouble() * 60 : 2 + Math.Pow(_random.NextDouble(), 1.5) * 110;
        var reach = BallRadius + power;
        var tip = new Vec((int)(-Math.Cos(angle) * reach * 65536), (int)(-Math.Sin(angle) * reach * 65536));
        var spin = new Vec(0, 0);

        if (_random.Next(2) == 0)
        {
            // Whole steps, as the spin mark gives them.
            var spinAngle = _random.NextDouble() * Math.PI * 2;
            var spinReach = _random.NextDouble() * FurthestSpin;
            spin = new Vec((int)(Math.Cos(spinAngle) * spinReach) << 16, (int)(Math.Sin(spinAngle) * spinReach) << 16);
        }

        return (tip, spin);
    }

    /// <summary>Where one of the other balls on the table is.</summary>
    private Vec? Target()
    {
        var onTable = new List<Vec>();

        for (var ball = 1; ball < Table.Count; ball++)
        {
            if (Table.IsInPlay(Game.Balls.Balls[ball]))
            {
                onTable.Add(Game.Balls.Balls[ball].Place);
            }
        }

        return onTable.Count == 0 ? null : onTable[_random.Next(onTable.Count)];
    }

    private void AddState()
    {
        if (_digest is null)
        {
            return;
        }

        _state.Clear();
        _state.WriteBoolean(Game.Rules.Phase == RulesPhase.Moving);

        for (var ball = 0; ball < Table.Count; ball++)
        {
            var (place, motion, _, pocket) = Game.Balls.Balls[ball];
            Write(place);
            _state.WriteByte((sbyte)pocket);
            _state.WriteBoolean(motion.Sliding);
            Write(motion.Velocity);
            Write(motion.Roll);
            _state.WriteInt(motion.Spin);
        }

        _digest.AppendData(_state.WrittenSpan);
    }

    private void Write(Vec vector)
    {
        _state.WriteInt(vector.X);
        _state.WriteInt(vector.Y);
    }

    private void AddRules() => _digest?.AppendData(Encoding.UTF8.GetBytes(Game.Rules.ToString()));
}
