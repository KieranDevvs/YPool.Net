using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using YPool.Common.Pool;

namespace YPool.Common.Tests.Fuzz;


/// <summary>
/// The rules every shot must keep, checked over a whole <see cref="ShotBatch"/> at once: each tick's row of 16 balls
/// is two 8-wide vectors, so each check handles eight balls an instruction, and a lane is only looked at alone when
/// it breaks a rule. Also measures how close the physics comes to each limit, to set them by.
/// </summary>
public static class ShotChecks
{
    private const float Scale = 1f / 65536;

    private static readonly TableGeometry Geometry = new PoolContext(() => 0.0).Geometry;
    private static readonly Vector256<int> LaneNumbers = Vector256.Create(0, 1, 2, 3, 4, 5, 6, 7);
    private static readonly Vector256<int> OnTable = Vector256.Create(-1);

    // Where a ball on the table may be (inside the cushions; a pocket's mouth is checked on its own).
    private static readonly int InLeft = Geometry.InArea.Left.Raw;
    private static readonly int InTop = Geometry.InArea.Top.Raw;
    private static readonly int InRight = (Geometry.InArea.Left + Geometry.InArea.Width).Raw;
    private static readonly int InBottom = (Geometry.InArea.Top + Geometry.InArea.Height).Raw;

    /// <summary>
    /// Checks every shot in <paramref name="batch"/>, adding what's found to <paramref name="findings"/>, and offering
    /// each shot to <paramref name="nearMisses"/> by how near it came to each limit.
    /// </summary>
    public static void Check(ShotBatch batch, FuzzLimits limits, FuzzFindings findings, NearMissPool? nearMisses = null)
    {
        foreach (var shot in batch.Shots)
        {
            findings.Shots++;
            findings.Ticks += shot.Length - 1;

            if (!shot.Stopped)
            {
                findings.Add(new FuzzViolation(FuzzViolationKind.NeverStopped, shot.Shot, shot.Length - 1, -1, -1, 0, 0));
            }

            CheckShot(batch, shot, limits, findings, nearMisses);
        }

        findings.Diagnosed += batch.Diagnosed;

        foreach (var (what, count) in batch.FixUps)
        {
            findings.FixUps[what] = findings.FixUps.GetValueOrDefault(what) + count;
        }
    }

    private static void CheckShot(ShotBatch batch, BatchShot shot, FuzzLimits limits, FuzzFindings findings, NearMissPool? nearMisses)
    {
        var minimumSquared = Vector256.Create((float)(limits.MinimumDistance * limits.MinimumDistance));
        var jumpFactor = Vector256.Create((float)limits.JumpFactor);
        var jumpSlack = Vector256.Create((float)limits.JumpSlack);
        var end = shot.Start + shot.Length;

        // The fastest any ball can come to go, from the strike: no ball may go much faster later.
        var strikeSpeed = shot.StrikeSpeed;
        var speedLimit = (float)(strikeSpeed * limits.SpeedFactor + limits.SpeedSlack);
        var speedLimitSquared = Vector256.Create(speedLimit * speedLimit);
        var closest = Vector256.Create(float.MaxValue);
        var furthestBeyond = Vector256.Create(float.MinValue);
        var fastest = Vector256<float>.Zero;
        var nearestJump = Vector256<float>.Zero;

        var rowFastest = Fastest(batch, shot.Start);

        for (var row = shot.Start; row < end; row++)
        {
            // A ball can be hit and stopped again within a tick: the fastest any ball went at either end of the tick
            // is as far as any could have moved in it.
            var nextFastest = row + 1 < end ? Fastest(batch, row + 1) : 0;
            var tickSpeed = Vector256.Create(MathF.Sqrt(MathF.Max(rowFastest, nextFastest)));
            rowFastest = nextFastest;

            for (var half = 0; half < ShotBatch.Balls; half += 8)
            {
                var offset = row * ShotBatch.Balls + half;
                var onTable = Vector256.Equals(Load(batch.Slot, offset), OnTable);

                // Faster than the strike made anything.
                var speeds = Speeds(batch, row, half);
                fastest = Vector256.Max(fastest, speeds & onTable.AsSingle());

                for (var lanes = Lanes(Vector256.GreaterThan(speeds, speedLimitSquared) & onTable.AsSingle()); lanes != 0; lanes &= lanes - 1)
                {
                    var lane = Lane(lanes);
                    findings.Add(new FuzzViolation(FuzzViolationKind.SpeedUp, shot.Shot, row - shot.Start, half + lane, -1,
                        MathF.Sqrt(speeds.GetElement(lane)), strikeSpeed));
                }

                // Past the cushions (outside the area a ball's centre may be in, except a pocket's mouth).
                var x = Load(batch.X, offset);
                var y = Load(batch.Y, offset);
                var outside = Vector256.LessThan(x, Vector256.Create(InLeft)) | Vector256.GreaterThanOrEqual(x, Vector256.Create(InRight))
                    | Vector256.LessThan(y, Vector256.Create(InTop)) | Vector256.GreaterThanOrEqual(y, Vector256.Create(InBottom));

                for (var lanes = Lanes((outside & onTable).AsSingle()); lanes != 0; lanes &= lanes - 1)
                {
                    var lane = Lane(lanes);
                    OffTable(shot, row, half + lane, x.GetElement(lane), y.GetElement(lane), findings);
                }

                // Further in a tick than its speed allows (the tick from this row to the next).
                if (row + 1 < end)
                {
                    var next = offset + ShotBatch.Balls;
                    var onTableNext = Vector256.Equals(Load(batch.Slot, next), OnTable);
                    var movedX = Vector256.ConvertToSingle(Load(batch.X, next) - x) * Scale;
                    var movedY = Vector256.ConvertToSingle(Load(batch.Y, next) - y) * Scale;
                    var moved = Vector256.Sqrt(movedX * movedX + movedY * movedY);
                    var speed = tickSpeed;
                    var both = (onTable & onTableNext).AsSingle();
                    furthestBeyond = Vector256.Max(furthestBeyond, Vector256.ConditionalSelect(both, moved - speed, Vector256.Create(float.MinValue)));
                    var allowed = speed * jumpFactor + jumpSlack;
                    nearestJump = Vector256.Max(nearestJump, Vector256.ConditionalSelect(both, moved / allowed, Vector256<float>.Zero));

                    for (var lanes = Lanes(Vector256.GreaterThan(moved, allowed) & both); lanes != 0; lanes &= lanes - 1)
                    {
                        var lane = Lane(lanes);
                        findings.Add(new FuzzViolation(FuzzViolationKind.Jump, shot.Shot, row + 1 - shot.Start, half + lane, -1,
                            moved.GetElement(lane), allowed.GetElement(lane)));
                    }
                }
            }

            closest = Vector256.Min(closest, Overlaps(batch, shot, row, minimumSquared, limits, findings));
        }

        var closestDistance = MathF.Sqrt(Smallest(closest));
        findings.Closest = Math.Min(findings.Closest, closestDistance);
        findings.FurthestBeyondSpeed = Math.Max(findings.FurthestBeyondSpeed, Largest(furthestBeyond));

        if (strikeSpeed > 0)
        {
            findings.FastestAfterStrike = Math.Max(findings.FastestAfterStrike, MathF.Sqrt(Largest(fastest)) / strikeSpeed);
        }

        // How near each limit the shot came (1: at it).
        if (nearMisses is not null)
        {
            if (closestDistance < float.MaxValue)
            {
                nearMisses.Offer(FuzzViolationKind.Overlap, shot.Shot, (20 - closestDistance) / (20 - limits.MinimumDistance));
            }

            nearMisses.Offer(FuzzViolationKind.Jump, shot.Shot, Largest(nearestJump));
            nearMisses.Offer(FuzzViolationKind.SpeedUp, shot.Shot, MathF.Sqrt(Largest(fastest)) / speedLimit);
        }
    }

    /// <summary>
    /// Every pair of balls on the table at <paramref name="row"/>: each ball against the whole row (two vectors), only
    /// the balls after it counted. Returns the closest pairs' squared distances, lane by lane.
    /// </summary>
    private static Vector256<float> Overlaps(ShotBatch batch, BatchShot shot, int row, Vector256<float> minimumSquared, FuzzLimits limits, FuzzFindings findings)
    {
        var start = row * ShotBatch.Balls;
        var closest = Vector256.Create(float.MaxValue);

        for (var ball = 0; ball < ShotBatch.Balls - 1; ball++)
        {
            if (batch.Slot[start + ball] != -1)
            {
                continue;
            }

            var ballX = Vector256.Create(batch.X[start + ball]);
            var ballY = Vector256.Create(batch.Y[start + ball]);

            for (var half = 0; half < ShotBatch.Balls; half += 8)
            {
                // Only the balls after this one (each pair once), on the table.
                if (half + 7 <= ball)
                {
                    continue;
                }

                var offset = start + half;
                var later = Vector256.GreaterThan(LaneNumbers + Vector256.Create(half), Vector256.Create(ball));
                var counted = (later & Vector256.Equals(Load(batch.Slot, offset), OnTable)).AsSingle();
                var apartX = Vector256.ConvertToSingle(Load(batch.X, offset) - ballX) * Scale;
                var apartY = Vector256.ConvertToSingle(Load(batch.Y, offset) - ballY) * Scale;
                var squared = apartX * apartX + apartY * apartY;
                closest = Vector256.Min(closest, Vector256.ConditionalSelect(counted, squared, Vector256.Create(float.MaxValue)));

                for (var lanes = Lanes(Vector256.LessThan(squared, minimumSquared) & counted); lanes != 0; lanes &= lanes - 1)
                {
                    var lane = Lane(lanes);
                    findings.Add(new FuzzViolation(FuzzViolationKind.Overlap, shot.Shot, row - shot.Start, ball, half + lane,
                        MathF.Sqrt(squared.GetElement(lane)), limits.MinimumDistance));
                }
            }
        }

        return closest;
    }

    /// <summary>A ball outside the cushions: fine in a pocket's mouth, broken anywhere else.</summary>
    private static void OffTable(BatchShot shot, int row, int ball, int x, int y, FuzzFindings findings)
    {
        foreach (var box in PoolLayout.WholePocketBoxes)
        {
            var left = box[0] * 65536L;
            var top = box[1] * 65536L;

            if (x >= left && x < left + box[2] * 65536L && y >= top && y < top + box[3] * 65536L)
            {
                return;
            }
        }

        var beyondX = Math.Max(InLeft - x, x - InRight + 1);
        var beyondY = Math.Max(InTop - y, y - InBottom + 1);
        findings.Add(new FuzzViolation(FuzzViolationKind.OffTable, shot.Shot, row - shot.Start, ball, -1, Math.Max(beyondX, beyondY) * (double)Scale, 0));
    }

    /// <summary>The fastest any ball goes at <paramref name="row"/>, squared.</summary>
    private static float Fastest(ShotBatch batch, int row) => MathF.Max(Largest(Speeds(batch, row, 0)), Largest(Speeds(batch, row, 8)));

    /// <summary>Eight balls' squared speeds (pixels a tick), from <paramref name="half"/> on in <paramref name="row"/>.</summary>
    private static Vector256<float> Speeds(ShotBatch batch, int row, int half)
    {
        var offset = row * ShotBatch.Balls + half;
        var speedX = Vector256.ConvertToSingle(Load(batch.VelocityX, offset)) * Scale;
        var speedY = Vector256.ConvertToSingle(Load(batch.VelocityY, offset)) * Scale;

        return speedX * speedX + speedY * speedY;
    }

    /// <summary>
    /// The lanes set in <paramref name="mask"/>, one bit each (a rule broken: rare, so the checks loop over them
    /// without allocating anything when there are none).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Lanes(Vector256<float> mask) => Vector256.ExtractMostSignificantBits(mask);

    /// <summary>The lowest lane set in <paramref name="lanes"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Lane(uint lanes) => System.Numerics.BitOperations.TrailingZeroCount(lanes);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<int> Load(int[] column, int offset) =>
        Vector256.LoadUnsafe(ref MemoryMarshal.GetArrayDataReference(column), (nuint)offset);

    /// <summary>The largest of the eight lanes.</summary>
    private static float Largest(Vector256<float> vector)
    {
        var result = vector.GetElement(0);

        for (var lane = 1; lane < 8; lane++)
        {
            result = MathF.Max(result, vector.GetElement(lane));
        }

        return result;
    }

    /// <summary>The smallest of the eight lanes.</summary>
    private static float Smallest(Vector256<float> vector)
    {
        var result = vector.GetElement(0);

        for (var lane = 1; lane < 8; lane++)
        {
            result = MathF.Min(result, vector.GetElement(lane));
        }

        return result;
    }
}
