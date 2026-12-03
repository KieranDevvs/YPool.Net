using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Toolkit;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Tests;

/// <summary>
/// A stand-in for the table window (the lead's PoolTableWindow): an <see cref="IPoolAreaHandler"/> and
/// <see cref="IPoolHandler"/> that does for the drawing what the original pool table did (the shooter's view:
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
        // The 9-ball rack shuffle uses the context's random source: 0 keeps the rack unshuffled (in its initial order).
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
    public bool CueActive() => Area?.CueSprite is not null && Area.CueSprite.IsAiming;

    public void ShowMessage(string s) => Log.Add($"Fd:{s}");

    public bool PullHintPending
    {
        get => _pullHint;
        set => _pullHint = value;
    }

    public List<PoolBall> GetBallInPlayArea() => Pool.GetBallsInPlayArea();

    public YRectangle? BounceArea => Pool.Context.Geometry.OutOfBounceArea;

    public YIPoint? CenterPoint => Pool.Context.Geometry.CenterPoint;

    public FixedRectangle? InArea => Pool.Context.Geometry.InArea;

    public Fixed LinearFriction => Pool.Context.Geometry.LinearFriction;

    public int MySitIndex => Pool.Turn;

    public Obstacle[]? Obstacles => Pool.Context.Geometry.Obstacles;

    public FixedRectangle? PlayArea => Pool.Context.Geometry.PlayAreaBalls;

    public YRectangle? PocketArea => Pool.Context.Geometry.OutOfPocketArea;

    public PoolGame GetPool() => Pool;


    public Fixed RotationFriction => Pool.Context.Geometry.RotationFriction;

    public Fixed SideRotationFriction => Pool.Context.Geometry.SideRotationFriction;

    public int SitCount => !Pool.Training ? 2 : 1;

    public Pocket[]? Slots => Pool.Context.Geometry.Pockets;

    public bool HaveInitialTimePerMove() => Pool.InitialTimePerMove > 0;

    public void ShowTurnHint() => Log.Add("Hd");

    public bool IsMyTurn() => Pool.IsSameTurn(MySitIndex);

    public bool IsSmallWindows() => Small;

    public string LookupString(TextId id) => Strings.LookupString(id);

    public void Reset() => Log.Add("reset");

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

    // ---- IPoolHandler (what the original pool table did with the area) ----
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
        Area.ShowGroups(Pool.Group0);
        int targetBall;

        if ((targetBall = Pool.Rules.GetTargetBall()) != -1)
        {
            Area.ShowGroups(BallGroup.None);
            Area.ShowTargetBall(Pool.Turn, targetBall);
        }
    }

    public override void OnGroupsAssigned(BallGroup type0) => Area.ShowGroups(type0);

    public override void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin)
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
        Area.ShowGroups(Pool.Group0);

        if (Pool.Rules.IsNineBall)
        {
            Area.ShowNumbers();
        }

        int targetBall;

        if ((targetBall = Pool.Rules.GetTargetBall()) != -1)
        {
            Area.ShowGroups(BallGroup.None);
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
            Area.ShowGroups(BallGroup.None);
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
            var timePerMove = Pool.InitialTimePerMove;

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

    /// <summary>
    /// Our turn: selects the cue ball and, while the game runs, shows the cue aimed at the target ball (the my-turn
    /// view, restored without a snapshot).
    /// </summary>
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

    private void NotMyTurn()
    {
        Area.Deactivate();

        if (!Pool.Running || Pool.Phase != GamePhase.Aiming)
        {
            Area.HideCue();
        }
    }

    /// <summary>The highlight offsets the recording gallery fixes (BallSprite starts them at random).</summary>
    public static readonly float[][] Rolls = Enumerable.Range(0, 16).Select(index => new[] { (index % 5 - 2) * 2.5F, (index % 3 - 1) * 3.5F }).ToArray();

    public void FixRolls()
    {
        var sprites = Area.BallSprites;

        for (var i = 0; i < sprites.Length; i++)
        {
            sprites[i].RollOffset.SetCoordinates(Rolls[i % 16][0], Rolls[i % 16][1]);
        }
    }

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
