using System;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.NineBallSetup</c>.</summary>
[SnapshotState]
public sealed partial class NineBallSetup : PoolSetup
{
    internal static readonly YIPoint[] InitialPositions =
    [
        PixelPoint(154, 148), PixelPoint(393, 149), PixelPoint(412, 160), PixelPoint(412, 138), PixelPoint(431, 126), PixelPoint(469, 149), PixelPoint(431, 172), PixelPoint(450, 137), PixelPoint(450, 161), PixelPoint(431, 149),
    ];

    /// <summary>Java <c>createRackPos</c>: shuffle balls 2..8 of the diamond using <paramref name="mathRandom"/>.</summary>
    internal static YIPoint[] CreateRackPositions(Func<double> mathRandom)
    {
        var rack = (YIPoint[])InitialPositions.Clone();

        for (var j = 2; j < 9; j++)
        {
            var swapIndex = j + (int)(mathRandom() * (9 - j));
            (rack[j], rack[swapIndex]) = (rack[swapIndex], rack[j]);
        }

        return rack;
    }

    private PoolBall _whiteBall = null!;
    private int _whiteBallIndex;
    private YIPoint[] _rackPositions;

    /// <summary>Java <c>e</c>: the lowest ball on the table, which must be hit first.</summary>
    public int TargetBall = 1;

    /// <summary>Java <c>f</c>/<c>g</c>: consecutive fouls by seat 0 and seat 1 (three in a row loses).</summary>
    public int Fouls0;

    public int Fouls1;

    public NineBallSetup(PoolGame pool) : base(pool)
    {
        _whiteBallIndex = 0;
        TargetBall = 1;
        _rackPositions = CreateRackPositions(pool.Context.MathRandom);
    }

    public override bool IsNineBall => true;

    public override FixedRectangle GetAimBallInitialArea() => Pool.Context.Geometry.AimBallInitialArea;

    public override int BallCount => 10;

    public override YIPoint GetInitialPosition(int index) => index >= _rackPositions.Length ? new YIPoint() : _rackPositions[index];

    public override int GetSlotIndex() => -1;

    public override RulesVerdict JudgeShot()
    {
        var gameOver = false;
        var foul = false;

        if (IsFoul() || WhiteBallPocketed())
        {
            if (Pool.Turn == 0)
            {
                if (Fouls0 == 2)
                {
                    WinFlag = false;
                    gameOver = true;
                }
                else
                {
                    Fouls0++;
                    TurnChanged = true;
                }
            }
            else if (Fouls1 == 2)
            {
                WinFlag = false;
                gameOver = true;
            }
            else
            {
                Fouls1++;
                TurnChanged = true;
            }

            foul = true;
        }
        else
        {
            if (Pool.Turn == 0)
            {
                Fouls0 = 0;
            }
            else
            {
                Fouls1 = 0;
            }

            if (Pool.Pocketed)
            {
                if (Pool.GetBall(9).InSlot)
                {
                    gameOver = true;
                    WinFlag = true;
                }

                TurnChanged = false;
            }
            else
            {
                TurnChanged = true;
            }
        }

        if (gameOver)
        {
            return RulesVerdict.GameOver;
        }

        if (foul)
        {
            if (Pool.GetBall(9).InSlot)
            {
                Pool.PlaceBallAvoidingOverlap(Pool.GetBall(9), InitialPositions[9].X, InitialPositions[9].Y);
            }

            if (_whiteBall.InSlot || Pool.IsRackUntouched())
            {
                Pool.PlaceBallAvoidingOverlap(Pool.GetBall(0), InitialPositions[0].X, InitialPositions[0].Y);
            }

            Pool.SetInitialAimState(true);
        }
        else
        {
            Pool.SetInitialAimState(false);
        }

        return RulesVerdict.Continue;
    }

    public override PoolBall? WhiteBall => _whiteBall;

    public override void InitializeWB()
    {
        _whiteBall = Pool.GetBall(_whiteBallIndex);
        Fouls0 = 0;
        Fouls1 = 0;
    }

    public override bool IsFoul()
    {
        if (!Pool.TurnCollided)
        {
            return true;
        }

        if (!Pool.SideCollided && !Pool.Pocketed)
        {
            return true;
        }

        return Pool.FirstCollidedBall!.Index != TargetBall;
    }

    public override bool IsWhiteBall(PoolBall ball) => ReferenceEquals(ball, _whiteBall);

    public override bool RestrictsBreakPlacement() => true;

    public override bool CanPlaceBall(PoolBall ball) => IsWhiteBall(ball) && Pool.GetInitialAimState();

    public override void Read(WireReader input)
    {
        Fouls0 = input.ReadInt();
        Fouls1 = input.ReadInt();
    }

    public override void OnStrike() => TargetBall = GetTargetBall();

    public override int GetTargetBall()
    {
        var balls = Pool.Balls;

        for (var j = 0; j < BallCount; j++)
        {
            var ball = balls[j];

            if (!ReferenceEquals(ball, _whiteBall) && !ball.InSlot)
            {
                return ball.Index;
            }
        }

        return 0;
    }

    public override bool WhiteBallPocketed() => Pool.TurnPocketed.Contains(_whiteBall);

    public override void Write(WireWriter output)
    {
        output.WriteInt(Fouls0);
        output.WriteInt(Fouls1);
    }
}
