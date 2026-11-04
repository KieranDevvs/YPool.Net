namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.EightBallSetup</c>.</summary>
[SnapshotState]
public sealed partial class EightBallSetup : PoolSetup
{
    internal static readonly YIPoint[] InitialPositions = SixteenBallRack();

    private const int WhiteBallIndex = 0;
    private const int BlackBallIndex = 6;
    private PoolBall _whiteBall = null!;
    private PoolBall _blackBall = null!;

    public EightBallSetup(PoolGame pool) : base(pool)
    {
    }

    public override FixedRectangle GetAimBallInitialArea() => Pool.Context.Geometry.AimBallInitialArea;

    public override int BallCount => 16;

    public override YIPoint GetInitialPosition(int index) => index >= InitialPositions.Length ? new YIPoint() : InitialPositions[index];

    public override int GetSlotIndex()
    {
        var group = Pool.Turn != 0 ? Pool.Group1 : Pool.Group0;

        if (group == 0)
        {
            return -1;
        }

        var onTable = Pool.GetBallsInPlayArea();

        if (!onTable.Contains(_blackBall))
        {
            return -1;
        }

        for (var j = 0; j < onTable.Count; j++)
        {
            if (onTable[j].Group == group)
            {
                return -1;
            }
        }

        return 1;
    }

    public override RulesVerdict JudgeShot()
    {
        var winFlag = true;
        var turnChanged = true;
        var gameOver = false;
        var foul = false;

        if (IsFoul() || WhiteBallPocketed())
        {
            foul = true;
        }

        var group = Pool.Turn != 0 ? Pool.Group1 : Pool.Group0;

        if (Pool.Pocketed)
        {
            if (Pool.TurnPocketed.Count == 1)
            {
                if (ReferenceEquals(Pool.TurnPocketed[0], _whiteBall))
                {
                    TurnChanged = turnChanged;
                    Pool.PlaceBallAvoidingOverlap(Pool.GetBall(0), InitialPositions[0].X, InitialPositions[0].Y);
                    Pool.SetInitialAimState(true);

                    return RulesVerdict.Continue;
                }
            }
            else if (_whiteBall.InSlot)
            {
                Pool.TurnPocketed.Remove(_whiteBall);
            }
        }

        if (Pool.Pocketed)
        {
            if (Pool.Group0 != BallGroup.None)
            {
                if (Pool.TurnPocketed.Contains(_blackBall))
                {
                    if (!GroupOnTable(group) && Pool.TurnCollided && Pool.FirstCollidedBall!.Group == BallGroup.None)
                    {
                        var ownBallPocketed = false;

                        for (var j = 0; j < Pool.TurnPocketed.Count; j++)
                        {
                            if (Pool.TurnPocketed[j].Group != group)
                            {
                                continue;
                            }

                            ownBallPocketed = true;

                            break;
                        }

                        gameOver = true;

                        if (Pool.SelectedSlotIndex != _blackBall.Slot)
                        {
                            Pool.OnWrongPocket();
                        }

                        winFlag = !ownBallPocketed && Pool.IsOnTable(_whiteBall) && Pool.SelectedSlotIndex == _blackBall.Slot;
                    }
                    else
                    {
                        gameOver = true;
                        winFlag = Pool.FirstStrike;
                    }
                }
                else if (Pool.TurnCollided && Pool.FirstCollidedBall!.Group == group)
                {
                    var ownBallPocketed = false;

                    for (var k = 0; k < Pool.TurnPocketed.Count; k++)
                    {
                        if (Pool.TurnPocketed[k].Group != group)
                        {
                            continue;
                        }

                        ownBallPocketed = true;

                        break;
                    }

                    if (ownBallPocketed)
                    {
                        turnChanged = !Pool.IsOnTable(_whiteBall);
                    }
                }
            }
            else if (Pool.TurnPocketed.Contains(_blackBall))
            {
                gameOver = true;
                winFlag = false;
            }
            else
            {
                var sameGroup = true;
                var firstType = Pool.TurnPocketed[0].Group;

                for (var pocketedIndex = 0; pocketedIndex < Pool.TurnPocketed.Count; pocketedIndex++)
                {
                    var ballType = Pool.TurnPocketed[pocketedIndex].Group;

                    if (ballType == BallGroup.None || ballType == firstType)
                    {
                        continue;
                    }

                    sameGroup = false;

                    break;
                }

                if (sameGroup)
                {
                    var other = firstType != BallGroup.Solids ? BallGroup.Solids : BallGroup.Stripes;

                    if (!Pool.FirstStrike && Pool.FirstCollidedBall is not null && !ReferenceEquals(Pool.FirstCollidedBall, _blackBall))
                    {
                        Pool.AssignGroups(Pool.Turn != 0 ? other : firstType);
                    }
                }
                else
                {
                    TurnChanged = false;
                    WinFlag = winFlag;

                    if (foul)
                    {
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

                    return RulesVerdict.ChooseGroup;
                }

                turnChanged = !Pool.IsOnTable(_whiteBall) || ReferenceEquals(Pool.FirstCollidedBall, _blackBall);
            }
        }

        TurnChanged = turnChanged;
        WinFlag = winFlag;

        if (gameOver)
        {
            return RulesVerdict.GameOver;
        }

        if (foul)
        {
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
        _whiteBall = Pool.GetBall(WhiteBallIndex);
        _blackBall = Pool.GetBall(BlackBallIndex);
    }

    public override bool IsFoul()
    {
        if (!Pool.TurnCollided)
        {
            return true;
        }

        var group = Pool.Turn != 0 ? Pool.Group1 : Pool.Group0;

        if (ReferenceEquals(Pool.FirstCollidedBall, _blackBall))
        {
            return GroupOnTable(group);
        }

        if (group == 0 || Pool.GroupsJustAssigned)
        {
            return false;
        }

        return Pool.FirstCollidedBall!.Group != group;
    }

    public override bool IsWhiteBall(PoolBall ball) => ReferenceEquals(ball, _whiteBall);

    public override bool RestrictsBreakPlacement() => true;

    public override bool CanPlaceBall(PoolBall ball) => IsWhiteBall(ball) && Pool.GetInitialAimState();

    /// <summary>Java <c>typePocketed</c> (misnamed): some ball of <paramref name="group"/> is still on the table.</summary>
    private bool GroupOnTable(BallGroup group)
    {
        var balls = Pool.Balls;

        for (var j = 0; j < balls.Length; j++)
        {
            if (!balls[j].InSlot && balls[j].Group == group)
            {
                return true;
            }
        }

        return false;
    }

    public override bool WhiteBallPocketed() => Pool.TurnPocketed.Contains(_whiteBall);
}
