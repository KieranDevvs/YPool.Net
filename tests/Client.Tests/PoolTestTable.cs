using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Toolkit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;
using Aim = YPool.Common.Pool.Kernel.Aim;

namespace YPool.Client.Tests;

/// <summary>
/// A stand-in for the table window and the server behind it: an <see cref="IPoolAreaHandler"/> that plays by the proved rules at once,
/// with no connection between. The shot is always ours, whichever seat's it is, unless <see cref="IsWatching"/>. The gallery's baselines
/// come from a class like it (tools/ui-reference/GalleryPool.java). Everything that reaches it from the drawing is in <see cref="Log"/>.
/// </summary>
internal sealed class PoolTestTable : IPoolAreaHandler, IPoolEngineHandler
{
    public const int SitWidth = 120;
    public const int SitHeight = 24;

    public static readonly TableSettings EightBall = new(GameKind.EightBall, Training: false, Rated: false, Timer: 0, Forfeits: true);
    public static readonly TableSettings NineBall = EightBall with { Kind = GameKind.NineBall };
    public static readonly TableSettings Training = EightBall with { Training = true };
    public static readonly TableSettings Timed = EightBall with { Timer = 30 };

    private const int Number = 1;
    private const int First = 1;
    private const int Second = 2;

    private static readonly IStringLookup Strings = new ClientStringLookup(ClientStrings.Load("us"));

    private readonly bool _isSmall;
    private RoomState _room;
    private bool _isWatching;

    public PoolTestTable(TableSettings settings, bool isSmall = false)
    {
        _isSmall = isSmall;
        _room = RoomRules.OpenTable(RoomRules.Open(), settings, First, now: 0);
        Pool = new ShownGame(settings, this);
        Area = new PoolArea(this);
        Area.SetBackColor();
        Area.PoolAimer.SetTableColor(new RgbColor(45, 109, 43));
        Area.SetTableColor(new RgbColor(45, 109, 43));
    }

    public ShownGame Pool { get; }

    public PoolArea Area { get; }

    public List<string> Log { get; } = [];

    /// <summary>What the others at the table were shown of our cue.</summary>
    public List<CueView> Told { get; } = [];

    /// <summary>The last strike.</summary>
    public (int Ball, Vec Tip, Vec Spin) Struck { get; private set; }

    public TableState State => _room.Tables[Number];

    /// <summary>The server takes a ball that is placed. Otherwise it doesn't answer.</summary>
    public bool AnswersPlacing { get; set; } = true;

    /// <summary>A strike can be sent. Otherwise the table says at once that it wasn't.</summary>
    public bool TakesStrikes { get; set; } = true;

    /// <summary>The shot is somebody else's.</summary>
    public bool IsWatching
    {
        get => _isWatching;
        set
        {
            _isWatching = value;
            Follow();
        }
    }

    // ---- what the drawing needs ----

    public ShownGame GetPool() => Pool;

    public bool ShowsBalls => Screens.ShowsBalls(State);

    public Lineup Lineup => LineupFor(IsMyTurn() ? TableRules.SeatAt(State, Pool.Turn).Sitter : TableRules.Nobody);

    public CueView WatchedCue { get; set; }

    public bool PullHintPending { get; set; } = true;

    public int SitCount => Pool.Training ? 1 : 2;

    public bool HaveInitialTimePerMove() => Pool.Settings.Timer > 0;

    public bool IsMyTurn() => Pool.Running && !IsWatching;

    public bool IsSmallWindows() => _isSmall;

    public string LookupString(TextId id) => Strings.LookupString(id);

    public void ShowMessage(string message) => Log.Add($"message:{message}");

    public void ShowTurnHint() => Log.Add("hint");

    public void Reset() => Log.Add("reset");

    public void HandleCollision(CollisionKind kind)
    {
    }

    public YahooControl Front => Area.GetContainer()!;

    public YahooComponent GetSitContainer(int seat)
    {
        Log.Add($"sit{seat}:{SitWidth}x{SitHeight}");

        return new YahooControl(SitWidth, SitHeight);
    }

    public void CallPocket(int pocket) => Log.Add($"pocket:{pocket}");

    public bool Strike(int ball, Vec tip, Vec spin)
    {
        if (!TakesStrikes)
        {
            return false;
        }

        Log.Add("strike");
        Struck = (ball, tip, spin);

        return true;
    }

    public bool PlaceBall(int ball, Vec place)
    {
        var aim = default(Aim) with { Place = place };
        var facts = TablePlay.Facts(State, Pool.Engine.Now, CommandOf(TableCommandKind.PlaceBall, State.Game.Turn, choice: ball), aim, default);

        // As at a table window, which looks for itself first.
        if (!facts.Fits)
        {
            return false;
        }

        Log.Add($"place:{ball},{place.X >> 16},{place.Y >> 16}");

        if (AnswersPlacing)
        {
            Ask(TableCommandKind.PlaceBall, State.Game.Turn, choice: ball, aim: aim);
            Follow();
            Area.Player.Do(InputKind.Answer);
        }

        return true;
    }

    public void TellCue(CueView cue) => Told.Add(cue);

    // ---- what the engine tells ----

    public void HandleContact(Contact contact, int speed)
    {
    }

    public void HandleIterate()
    {
    }

    public void HandleStop()
    {
    }

    public void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, Vec roll, int spin)
    {
        if (Area is { Ready: true } area)
        {
            area.SetBallPosition(index, kind, null, Fixed.FromRaw(spin));
        }
    }

    // ---- the server's part ----

    /// <summary>Everyone sits down, seat 0 presses start, and the game begins, with every ball on its spot.</summary>
    /// <param name="first">Whose shot is the first.</param>
    public void Start(int first = 0)
    {
        Ask(TableCommandKind.Sit, seat: 0, choice: 0);

        if (!Pool.Training)
        {
            Ask(TableCommandKind.Come, seat: 1);
            Ask(TableCommandKind.Sit, seat: 1, choice: 1);
        }

        // At an unrated table the first press starts the game.
        Ask(TableCommandKind.Start, seat: 0, draw: first);

        for (var seat = 0; seat < SitCount && State.Game.Phase == RulesPhase.Confirming; seat++)
        {
            Ask(TableCommandKind.Confirm, seat);
        }

        Area.InitializeBalls();
        Follow();
        ShowTurnHint();

        if (HaveInitialTimePerMove())
        {
            Area.TimeLabel.SetCaption(Formater.FormatTimer(Pool.BallInHand ? 180 : Pool.Settings.Timer));
        }
    }

    /// <summary>The game is now as <paramref name="change"/> makes it, and the drawing hears of it.</summary>
    public void Change(Func<RulesState, RulesState> change) => Change(state => state with { Game = change(state.Game) });

    /// <summary>The shot is over, and the next one is seat <paramref name="turn"/>'s.</summary>
    public void NextShot(int turn, bool ballInHand = false) => Change(state => state with
    {
        Turn = state.Turn + 1,
        Game = state.Game with { Phase = RulesPhase.Aiming, Turn = turn, BallInHand = ballInHand },
    });

    /// <summary>The cue ball and ball 1 are here now, and every other ball is in a pocket.</summary>
    public void LeaveTwo((int X, int Y) cue, (int X, int Y) ball)
    {
        Pool.Engine.Settle([.. Pool.Balls.Select(each => each.Index switch
        {
            0 => new BallPosition(0, Fixed.FromInt(cue.X), Fixed.FromInt(cue.Y), -1),
            1 => new BallPosition(1, Fixed.FromInt(ball.X), Fixed.FromInt(ball.Y), -1),
            _ => new BallPosition(each.Index, Fixed.FromInt(470 - 20 * each.Index), Fixed.FromInt(317), 0),
        })]);
        Change(game => game with { OnTable = 0b11, BallInHand = false });
    }

    /// <summary>News of the table reaches the drawing.</summary>
    public void Follow()
    {
        Pool.Rules = State.Game;
        ref readonly var balls = ref Pool.Engine.Now;

        if (WatchedCue.Shot != State.Turn)
        {
            WatchedCue = Controls.FirstView(LineupFor(TableRules.Nobody) with { Shot = State.Turn }, balls.Balls, WatchedCue.Ball);
        }

        Area.Follow();
    }

    /// <summary>The highlight offsets the recording gallery fixes (BallSprite starts them at random).</summary>
    public static readonly float[][] Rolls = [.. Enumerable.Range(0, 16).Select(index => new[] { (index % 5 - 2) * 2.5F, (index % 3 - 1) * 3.5F })];

    public void FixRolls()
    {
        var sprites = Area.BallSprites;

        for (var i = 0; i < sprites.Length; i++)
        {
            sprites[i].RollOffset.SetCoordinates(Rolls[i % 16][0], Rolls[i % 16][1]);
        }
    }

    private void Change(Func<TableState, TableState> change)
    {
        _room = _room with { Tables = _room.Tables.SetItem(Number, change(State)) };
        Follow();
    }

    private Lineup LineupFor(int viewer)
    {
        ref readonly var balls = ref Pool.Engine.Now;

        return Controls.LineupOf(State, viewer, elapsed: 0, balls.Balls, balls.Racked);
    }

    private TableCommand CommandOf(TableCommandKind kind, int seat, int choice = 0)
    {
        var other = kind == TableCommandKind.Start ? TableRules.SeatAt(State, 1 - seat).Sitter : TableRules.Nobody;

        return new TableCommand(kind, seat == 0 ? First : Second, State.Opening, State.GameNumber, State.Turn, other, choice, ToLeave: false);
    }

    private void Ask(TableCommandKind kind, int seat, int choice = 0, Aim aim = default, int draw = 0)
    {
        var draws = new Draws(default, default, default, Power: 1 << 16);
        var done = TablePlay.Do(_room, Pool.Engine.Now, Number, CommandOf(kind, seat, choice), aim, default(TableFacts) with { Draw = draw }, draws, now: 0);

        if (done.Why != Refusal.None)
        {
            throw new InvalidOperationException($"{kind}: {done.Why}");
        }

        _room = done.Room;
        Pool.Engine.Load(done.Balls, default, BallPositionKind.Placed, isRolling: false);
    }
}
