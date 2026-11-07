using System;
using System.Collections.Generic;
using YPool.Common.Pool;

namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// Many shots' ticks in columns: for every tick of every shot one row of the 16 balls' positions, velocities and
/// slots (16.16 raw values, a slot of -1 on the table), each column one flat array. Filled shot by shot by the
/// simulation, then checked whole (<see cref="ShotChecks"/>), then emptied and filled again: the memory is allocated
/// once, and a row is two of the processor's 8-wide vectors.
/// <para>
/// It's checked once it holds <see cref="CheckAt"/> rows, a size that stays in the processor's cache, so the checks
/// read what the simulation just wrote from there; it has room for one more of the longest shot beyond that.
/// </para>
/// </summary>
public sealed class ShotBatch
{
    public const int Balls = FuzzShot.BallCount;

    /// <summary>A shot still moving after this many ticks is cut short (and reported: none should be).</summary>
    public const int MaxTicks = 6000;

    /// <param name="checkAt">The rows at which the batch is full (<see cref="IsFull"/>).</param>
    public ShotBatch(int checkAt)
    {
        if (checkAt < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(checkAt), "a batch holds at least a row");
        }

        CheckAt = checkAt;
        var rows = checkAt + MaxTicks + 1;
        Capacity = rows;
        X = new int[rows * Balls];
        Y = new int[rows * Balls];
        VelocityX = new int[rows * Balls];
        VelocityY = new int[rows * Balls];
        Slot = new int[rows * Balls];
    }

    /// <summary>How many rows the batch holds.</summary>
    public int Capacity { get; }

    /// <summary>The rows at which it's full.</summary>
    public int CheckAt { get; }

    public int[] X { get; }

    public int[] Y { get; }

    public int[] VelocityX { get; }

    public int[] VelocityY { get; }

    /// <summary>The pocket a ball is in, or -1 on the table.</summary>
    public int[] Slot { get; }

    /// <summary>The rows used.</summary>
    public int Rows { get; private set; }

    /// <summary>The shots in the batch: their row ranges, whether they stopped, and what they were.</summary>
    public List<BatchShot> Shots { get; } = [];

    /// <summary>What the engine reported in the shots it was asked to (collisions, cushions, its own direct moves of balls), by kind.</summary>
    public Dictionary<string, int> FixUps { get; } = new(StringComparer.Ordinal);

    /// <summary>How many of the batch's shots reported to <see cref="FixUps"/>.</summary>
    public int Diagnosed { get; private set; }

    /// <summary>Holds <see cref="CheckAt"/> rows or more: to be checked and emptied before another shot.</summary>
    public bool IsFull => Rows >= CheckAt;

    public void Clear()
    {
        Rows = 0;
        Shots.Clear();
        FixUps.Clear();
        Diagnosed = 0;
    }

    /// <summary>
    /// Plays <paramref name="shot"/> on a fresh table into the next rows: the state just after the strike, then after
    /// every tick until the balls stop. False when the table wouldn't take the strike (nothing is added).
    /// <paramref name="diagnose"/>: the engine's reports counted in <see cref="FixUps"/> (each costs it a string, so
    /// only some shots are asked).
    /// </summary>
    public bool Play(FuzzShot shot, bool diagnose = false)
    {
        if (Capacity - Rows < MaxTicks + 1)
        {
            throw new InvalidOperationException("the batch is full");
        }

        var game = shot.NewTable();

        if (diagnose)
        {
            Diagnosed++;
            game.Context.Diagnostic = (_, what, _, _) =>
            {
                // One kind for all the balls ("collision with ball 3" is a collision).
                var kind = what.StartsWith("collision", StringComparison.Ordinal) ? "collision"
                    : what.StartsWith("shift from intersect", StringComparison.Ordinal) ? "shift from intersect" : what;
                FixUps[kind] = FixUps.GetValueOrDefault(kind) + 1;
            };
        }

        if (!shot.Strike(game))
        {
            return false;
        }

        var start = Rows;
        var balls = game.Balls;
        Record(balls);
        var strikeSpeed = StrikeSpeed(balls);
        var ticks = 0;

        while (game.Engine.MovingExist() && ticks < MaxTicks)
        {
            game.Engine.HandleTimer(15);
            ticks++;
            Record(balls);

            // The strike's spin is put on the ball over its first tick, too.
            if (ticks == 1)
            {
                strikeSpeed = MathF.Max(strikeSpeed, StrikeSpeed(balls));
            }
        }

        Shots.Add(new BatchShot(shot, start, Rows - start, Stopped: !game.Engine.MovingExist(), strikeSpeed));

        return true;
    }

    /// <summary>
    /// The fastest any ball can come to go after the strike (pixels a tick), by the engine's spin model, which gives
    /// more than a real ball's spin could (that's the game's English): a sliding ball's roll speeds it up or slows it
    /// until it rolls, at (5 × its speed + 2 × its roll's) / 7 as a solid ball does, but after a collision, its roll
    /// pointing elsewhere than its velocity, the roll becomes speed outright; side spin is turned into speed along a
    /// cushion, all of it; and a collision only shares out what the balls have. So no ball goes faster than the
    /// fastest ball's speed, rolling speed or roll just after the strike, plus its side spin.
    /// </summary>
    private static float StrikeSpeed(PoolBall[] balls)
    {
        var fastest = 0f;

        foreach (var ball in balls)
        {
            var speed = ball.Velocity.Abs().ToFloat();
            var roll = ball.Roll.Abs().ToFloat();
            var rolling = (5 * speed + 2 * roll) / 7;
            fastest = MathF.Max(fastest, MathF.Max(MathF.Max(speed, rolling), roll) + ball.SpinState.Spin.Abs().ToFloat());
        }

        return fastest;
    }

    private void Record(PoolBall[] balls)
    {
        var row = Rows * Balls;

        for (var ball = 0; ball < Balls; ball++)
        {
            var poolBall = balls[ball];
            X[row + ball] = poolBall.X.Raw;
            Y[row + ball] = poolBall.Y.Raw;
            VelocityX[row + ball] = poolBall.Velocity.X.Raw;
            VelocityY[row + ball] = poolBall.Velocity.Y.Raw;
            Slot[row + ball] = poolBall.PocketIndex;
        }

        Rows++;
    }
}
