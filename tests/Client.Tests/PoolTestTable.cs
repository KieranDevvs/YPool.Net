using System.Collections.Generic;
using System.Linq;
using YPool.Client.Drawing;
using YPool.Client.Core.Text;
using YPool.Client.Pool;
using YPool.Client.Toolkit;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Tests;

/// <summary>
/// A stand-in for the table window (the lead's PoolTableWindow): an <see cref="IPoolAreaHandler"/> and
/// <see cref="IPoolHandler"/> that does for the drawing what Java <c>YahooPoolTable</c> does (the shooter's view:
/// my seat is always the one whose turn it is). The same class exists in tools/ui-reference/GalleryPool.java.
/// Everything that reaches it from the drawing is recorded in <see cref="Log"/>.
/// </summary>
internal sealed class PoolTestTable : NullPoolHandler, IPoolAreaHandler
{
    public const int SitWidth = 120;
    public const int SitHeight = 24;

    private static readonly IStringLookup Strings = new ClientStringLookup(ClientStrings.Load("us"));

    private bool _pullHint = true;

    public PoolTestTable(Dictionary<string, string> properties, bool small = false)
    {
        Small = small;
        // The 9-ball rack shuffle uses Math.random: 0 keeps the rack unshuffled (Java: rackPos = initPos).
        Pool = new PoolGame(new PoolContext(() => 0.0));
        var seats = properties.ContainsKey("training") || properties.ContainsKey("automat") ? 1 : 2;
        Pool.Initialize(properties, this, seats);
        Area = new PoolArea(this);
        Area.SetBackColor();
        Area.PoolAimer.SetTableColor(new RgbColor(45, 109, 43));
        Area.SetTableColor(new RgbColor(45, 109, 43));
    }

    public PoolGame Pool { get; }

    public PoolArea Area { get; }

    public bool Small { get; }

    public List<string> Log { get; } = [];

    /// <summary>Calls the table answers like the server would (ball placement is echoed back as accepted).</summary>
    public bool EchoPlacement { get; set; } = true;

    // ---- IPoolAreaHandler ----
    public bool CueActive() => Area?.CueSprite is not null && Area.CueSprite.IsAiming();

    public void ShowMessage(string s) => Log.Add($"Fd:{s}");

    public bool GetPullHintPending() => _pullHint;

    public List<PoolBall> GetBallInPlayArea() => Pool.GetBallsInPlayArea();

    public YRectangle? GetBounceArea() => Pool.GetProperty("OUT_OF_BOUNCE_AREA") as YRectangle;

    public YIPoint? GetCenterPoint() => Pool.GetProperty("CENTER_POINT") as YIPoint;

    public FixedRectangle? GetInArea() => Pool.Context.Geometry.InArea;

    public Fixed GetLinearFriction() => Pool.Context.Geometry.LinearFriction;

    public int GetMySitIndex() => Pool.Turn;

    public Obstacle[]? GetObstacles() => Pool.GetProperty("OBSTACLES") as Obstacle[];

    public FixedRectangle? GetPlayArea() => Pool.Context.Geometry.PlayAreaBalls;

    public YRectangle? GetPocketArea() => Pool.GetProperty("OUT_OF_POCKET_AREA") as YRectangle;

    public PoolGame GetPool() => Pool;

    public object? GetProperty(string name) => Pool.GetProperty(name);

    public Fixed GetRotationFriction() => Pool.Context.Geometry.RotationFriction;

    public Fixed GetSideRotationFriction() => Pool.Context.Geometry.SideRotationFriction;

    public int GetSitCount() => !Pool.Training ? 2 : 1;

    public Pocket[]? GetSlots() => Pool.GetProperty("SLOTS") as Pocket[];

    public bool HaveInitialTimePerMove() => Pool.GetIntProperty("INIT_TIME_PER_MOVE") > 0;

    public void ShowTurnHint() => Log.Add("Hd");

    public bool IsMyTurn() => Pool.IsSameTurn(GetMySitIndex());

    public bool IsSmallWindows() => Small;

    public string LookupString(int id) => Strings.LookupString(id);

    public void Reset() => Log.Add("reset");

    public void SetPullHintPending(bool value) => _pullHint = value;

    public void SetSlot(int slot) => Log.Add($"setSlot:{slot}");

    public void Strike() => Log.Add("strike");

    public YahooComponent GetSitContainer(int seat)
    {
        Log.Add($"sit{seat}:{SitWidth}x{SitHeight}");
        return new YahooControl(SitWidth, SitHeight);
    }

    public void UpdatePlacedBall(int index, Fixed x, Fixed y)
    {
        Log.Add($"updatePB:{index},{x},{y}");

        if (EchoPlacement)
        {
            Pool.DoUpdatePlacedBall(Pool.Turn, index, x, y);
        }
    }

    // ---- IPoolHandler (what YahooPoolTable does with the area) ----
    public override void HandleStart()
    {
        Area.ActivateBalls();
        Area.ShowCue();

        if (IsMyTurn())
        {
            MyTurn();
        }
        else
        {
            NotMyTurn();
        }

        Area.SwapArrow(Pool.Turn);
        Area.ShowGroups(Pool.GetType0());
        int targetBall;

        if ((targetBall = Pool.Rules.GetTargetBall()) != -1)
        {
            Area.ShowGroups(-1);
            Area.ShowTargetBall(Pool.Turn, targetBall);
        }
    }

    public override void OnGroupsAssigned(int type0) => Area.ShowGroups(type0);

    public override void HandleSetPosition(int index, int kind, Fixed x, Fixed y, YIVector? roll, Vel? spin)
    {
        var rollVector = new YVector();

        if (roll is not null)
        {
            rollVector.SetCoordinates(roll.X.ToFloat(), roll.Y.ToFloat());
        }
        else
        {
            rollVector.SetCoordinates(0.0F, 0.0F);
        }

        Area.SetBallPosition(index, kind, x, y, rollVector, spin);
    }

    public override void OnBallPlaced(PoolBall ball) => Area.BallPlaced(ball);

    public override void OnStateLoaded() => Area.InitializeBalls();

    public override void OnGameStarted()
    {
        Area.ActivateBalls();
        Area.ShowCue();
        Area.Activate();
        Area.SwapArrow(Pool.Turn);
        Area.ShowGroups(Pool.GetType0());

        if (Pool.Rules.IsNineBall)
        {
            Area.ShowNumbers();
        }

        int targetBall;

        if ((targetBall = Pool.Rules.GetTargetBall()) != -1)
        {
            Area.ShowGroups(-1);
            Area.ShowTargetBall(Pool.Turn, targetBall);
        }

        if (!Pool.Training)
        {
            if (IsMyTurn())
            {
                MyTurn();
            }
            else
            {
                NotMyTurn();
            }
        }
    }

    public override void OnPocketSelected(int pocket) => Area.SelectSlot(pocket);

    public override void OnTableReset() => Area.ActivateBalls();

    public override string? GetSeatName(int seat) => "X";

    public override void OnTurnChanged(int turn, bool ballInHand)
    {
        Area.SwapArrow(turn);

        if (Pool.Rules.IsNineBall)
        {
            Area.ShowNumbers();
        }

        int targetBall;

        if ((targetBall = Pool.Rules.GetTargetBall()) != -1)
        {
            Area.ShowGroups(-1);
            Area.ShowTargetBall(turn, targetBall);
        }

        if (IsMyTurn())
        {
            MyTurn();
        }
        else
        {
            NotMyTurn();
        }

        if (!Pool.Training)
        {
            var timePerMove = Pool.GetIntProperty("INIT_TIME_PER_MOVE");

            if (timePerMove > 0)
            {
                if (Pool.GetInitialAimState())
                {
                    timePerMove = 180;
                }

                Area.TimeLabel.SetCaption(Formater.FormatTimer(timePerMove));
            }
        }
    }

    /// <summary>Java <c>Jd</c> (restoreMyTurnView without a snapshot).</summary>
    private void MyTurn()
    {
        Area.SelectCueBall();

        if (Pool.Running)
        {
            Area.Activate();
            Area.ShowCue();
            var targetBall = Pool.Rules.GetTargetBall();

            if (targetBall != -1)
            {
                Area.CueSprite.AimTowards(Pool.GetBall(targetBall).ToFloatPoint());
            }

            Area.CueSprite.SetChanged(false);
            Area.English.SetChanged(false);
        }

        ShowTurnHint();
    }

    /// <summary>Java <c>Id</c>.</summary>
    private void NotMyTurn()
    {
        Area.Deactivate();

        if (!Pool.Running || Pool.CurrentState != 0)
        {
            Area.HideCue();
        }
    }

    /// <summary>The highlight offsets the Java gallery fixes (BallSprite's Math.random start).</summary>
    public static readonly float[][] Rolls = Enumerable.Range(0, 16).Select(index => new[] { (index % 5 - 2) * 2.5F, (index % 3 - 1) * 3.5F }).ToArray();

    public void FixRolls()
    {
        var sprites = Area.BallSprites;

        for (var i = 0; i < sprites.Length; i++)
        {
            sprites[i].RollOffset.SetCoordinates(Rolls[i % 16][0], Rolls[i % 16][1]);
        }
    }

    /// <summary>Java <c>pool.setup(); pool.setRunning(true)</c>.</summary>
    public void Start()
    {
        Pool.Setup();
        Pool.SetRunning(true);
    }

    public static Dictionary<string, string> Props(params string[] keysAndValues)
    {
        var properties = new Dictionary<string, string>();

        for (var i = 0; i < keysAndValues.Length; i += 2)
        {
            properties[keysAndValues[i]] = keysAndValues[i + 1];
        }

        return properties;
    }
}
