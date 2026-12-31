using System;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>
/// The table window's game area: the seat bar on top (turn arrows, the seat panels, the
/// players' groups, the shot clock; at a training table a Reset button), the <see cref="PoolAimer"/> (the table and
/// its balls), and the side column with the <see cref="English"/> control and the <see cref="PowerBar"/>. Owns the
/// <see cref="BallSprite"/>s, the <see cref="CueSprite"/> and the <see cref="PlayerControls"/>, and draws the game and the controls as
/// they are (<see cref="ShowGame"/>, <see cref="ShowControls"/>).
/// </summary>
public class PoolArea : YahooControl
{
    public PoolAimer PoolAimer { get; }

    public English English { get; }

    private readonly PowerBar _powerBar;

    /// <summary>Whose turn it is.</summary>
    public ArrowControl Arrow1 = null!;
    public ArrowControl Arrow2 = null!;

    /// <summary>Seat 0's bar (arrow, seat panel, label, group).</summary>
    public YahooControl Seat0Bar = null!;

    /// <summary>Seat 1's bar, or at a training table the cards blank / Reset button.</summary>
    public YahooControl Seat1Bar = null!;

    /// <summary>The shot clock's bar (two seats only).</summary>
    public YahooControl? TimeBar;

    /// <summary>The side column (english and power bar).</summary>
    public YahooControl SideBar;

    private YahooComponent? _resetButton;

    /// <summary>Each seat's group (or the ball to hit).</summary>
    private BallImage _groupImage0 = null!;
    private BallImage _groupImage1 = null!;

    private readonly IPoolAreaHandler _handler;

    /// <summary>The area's background, the seat bars', the side column's.</summary>
    private RgbColor _backgroundColor;
    private RgbColor _barColor;
    private RgbColor _sideBarColor;

    /// <summary>The shot clock.</summary>
    public YahooLabel TimeLabel;

    /// <summary>The ball sprites, by ball index.</summary>
    public BallSprite[] BallSprites = [];

    /// <summary>The pocket the arrow is over, or -1.</summary>
    private int _calledPocket = Pockets.None;

    /// <summary>The ball that is drawn in our hand, or -1.</summary>
    private int _carried = Controls.NoBall;

    /// <summary>What is drawn of the cue: null while there is none.</summary>
    private CueView? _shownCue;
    private bool _isOurCue;

    /// <summary>The balls may have moved since the shot was last predicted.</summary>
    private bool _ballsMoved;

    public CueSprite CueSprite { get; }

    /// <summary>Our controls.</summary>
    public PlayerControls Player { get; }

    /// <summary>The hands on them.</summary>
    public TableHands Hands { get; }

    /// <summary>The balls exist (<see cref="InitializeBalls"/> ran): input is handled.</summary>
    public bool Ready { get; private set; }

    public PoolArea(IPoolAreaHandler handler)
        : base(0)
    {
        _backgroundColor = new RgbColor(0, 51, 0);
        _barColor = new RgbColor(97, 143, 97);
        _sideBarColor = new RgbColor(124, 179, 124);

        TimeLabel = new YahooLabel("00:00", TextAlignment.Center, 60);
        _handler = handler;

        CreateTopBar();
        Player = new PlayerControls(handler);
        var hands = Hands = new TableHands(this, Player);
        English = new English(hands);
        English.SetCaption(_handler.LookupString(TextId.English));
        var isSmall = _handler.IsSmallWindows();
        PoolAimer = new PoolAimer(handler, hands, !isSmall);
        Add(PoolAimer, 13, 0, 0, 2, 9, 0, 1, 0, 1, 1, 1);
        SideBar = new YahooControl(0);

        if (!isSmall)
        {
            SideBar.Add(English, 18, 0, 0, 1, 1, 0, 0);
            English.SetVisible(true);
        }

        _powerBar = new PowerBar(handler, hands);
        SideBar.Add(_powerBar, 17, 3, 3, 1, 1, 0, 1);
        SideBar.SetBackColor(_sideBarColor);
        Add(SideBar, 17, 3, 3, 1, 10, 2, 0, 1, 0, 1, 1);
        CueSprite = new CueSprite(PoolAimer, hands);
        Player.Changed += ShowControls;
    }

    /// <summary>The power bar (for tests).</summary>
    public PowerBar PowerBar => _powerBar;

    /// <summary>The training table's Reset button (null with two seats).</summary>
    public YahooComponent? ResetButton => _resetButton;

    /// <summary>The group images (for tests).</summary>
    public BallImage GroupImage0 => _groupImage0;

    public BallImage GroupImage1 => _groupImage1;

    /// <summary>Training table: shows the Reset button (card 1) while the balls may be racked again.</summary>
    public void OfferReset(bool isOffered)
    {
        var card = isOffered ? 1 : 0;

        if (Seat1Bar.Card != card)
        {
            Seat1Bar.ShowCard(card);
        }
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        if (!Ready)
        {
            return true;
        }

        if (e.Target == _resetButton)
        {
            _handler.Reset();
            Invalidate();

            return true;
        }

        return false;
    }

    /// <summary>
    /// The game has moved ball <paramref name="index"/>, which rolled by <paramref name="roll"/> with <paramref name="spin"/>. Before the
    /// sprites are made there is nothing to move: they are made where the balls are.
    /// </summary>
    public void SetBallPosition(int index, BallPositionKind kind, YVector? roll, Fixed spin)
    {
        if (!Ready)
        {
            return;
        }

        _ballsMoved = true;
        BallSprites[index].Turn(roll, spin);
        ShowBall(index, BallView.Whole);

        if (kind == BallPositionKind.Pocketed)
        {
            _handler.HandleCollision(CollisionKind.Pocket);
        }
    }

    /// <summary>
    /// Draws every ball where it is, or, with smooth motion (not in the original), where it is on its way there when
    /// <paramref name="part"/> of <see cref="BallView.Whole"/> of the time to the next tick has gone by.
    /// </summary>
    public void ShowBalls(int part = BallView.Whole)
    {
        for (var ball = 0; ball < BallSprites.Length; ball++)
        {
            ShowBall(ball, part);
        }
    }

    private void ShowBall(int ball, int part)
    {
        // One in our hand is drawn there.
        if (ball != _carried)
        {
            BallSprites[ball].Show(_handler.ShowsBalls ? _handler.GetPool().Engine.Drawn(ball, part) : default);
        }
    }

    /// <summary>How far the last tick moved a ball as it is drawn, in pixels.</summary>
    public float MovedInTick(int ball)
    {
        var engine = _handler.GetPool().Engine;
        var from = engine.Drawn(ball, 0).Centre;
        var to = engine.Drawn(ball).Centre;

        return MathF.Sqrt(MathF.Pow(Pixels(to.X - from.X), 2) + MathF.Pow(Pixels(to.Y - from.Y), 2));
    }

    /// <summary>The balls are known: makes the sprites, and gives them and the cue to the aimer.</summary>
    public void InitializeBalls()
    {
        var before = BallSprites;
        CreateBallSprites();
        PoolAimer.RemoveBalls(before);
        PoolAimer.AddBalls(BallSprites);
        PoolAimer.SetCueSprite(CueSprite, _handler.Front);
        BallSprite.HideInSlot = _handler.IsSmallWindows();
        _carried = Controls.NoBall;
        Ready = true;
        ShowBalls();
    }

    /// <summary>Whose shot it is, what they play for, the numbers in 9-ball and the called pocket, as the game stands.</summary>
    public void ShowGame()
    {
        if (!Ready)
        {
            return;
        }

        var game = _handler.GetPool();
        Arrow1.SetVisible(game.Turn == 0);
        Arrow2.SetVisible(game.Turn != 0);
        ShowGroups(game.Group0);

        if (game.Running && game.TargetBall is var target and not Controls.NoBall)
        {
            var sprite = BallSprites[target];
            SetGroupImage(game.Turn, sprite.BaseImage, sprite.NumberImage);
        }

        if (game.Running && game.IsNineBall && !game.Training && game.IsAiming)
        {
            ShowNumbers();
        }

        var pocket = game.Running && game.IsAiming ? game.CalledPocket : Pockets.None;

        if (pocket != _calledPocket)
        {
            _calledPocket = pocket;

            if (pocket == Pockets.None)
            {
                PoolAimer.HideArrow();
            }
            else
            {
                PoolAimer.ShowArrow(pocket);
            }
        }
    }

    /// <summary>There is news of the table: our controls hear of it, and the game and the controls are drawn as they are now.</summary>
    public void Follow()
    {
        if (!Ready)
        {
            return;
        }

        Player.Follow();
        ShowBalls();
        ShowGame();
        ShowControls();
    }

    /// <summary>
    /// The cue, the pull, the spin mark and the ball in hand: while the shot is ours as our controls have them, and otherwise as the
    /// shooter's screen told.
    /// </summary>
    public void ShowControls()
    {
        if (!Ready)
        {
            return;
        }

        var state = Player.State;
        var isOurs = _handler.IsMyTurn();
        var isShown = isOurs ? Player.IsAiming : _handler.GetPool().IsAiming;
        var view = isOurs ? Controls.ViewOf(state) : _handler.WatchedCue;
        ShowCarried(isOurs ? state.Carried : Controls.NoBall, state.CarriedAt);
        ShowCue(isShown ? view : null, isOurs);
        English.ShowMark(view.Mark);
        _powerBar.SetPower(isShown ? view.Pull >> 16 : 0);

        if (isOurs && isShown && view.Pull > 0 && _handler.PullHintPending)
        {
            _handler.PullHintPending = false;

            if (!state.OnPull.Finger)
            {
                _handler.ShowMessage(_handler.LookupString(TextId.PressSpaceToShoot));
            }
        }

        PoolAimer.RequestUpdate();
    }

    /// <summary>The table's 10 ms tick.</summary>
    public void Tick()
    {
        if (!Ready)
        {
            return;
        }

        CueSprite.Glide();
        Player.Do(InputKind.Tick);
        Player.Do(InputKind.Tell);
    }

    private void ShowCue(CueView? cue, bool isOurs)
    {
        var before = _shownCue;
        var wasOurs = _isOurCue;
        _shownCue = cue;
        _isOurCue = isOurs;

        if (cue is not { } now)
        {
            CueSprite.Hide();
            PoolAimer.ClearAim();

            return;
        }

        var isSameShot = before is { } last && last.Shot == now.Shot && last.Ball == now.Ball && wasOurs == isOurs;

        if (isSameShot && !_ballsMoved && before!.Value.Cue == now.Cue && before.Value.Pull == now.Pull)
        {
            return;
        }

        if (before is { } other && other.Shot == now.Shot && other.Ball != now.Ball && isOurs)
        {
            _handler.ShowTurnHint();
        }

        _ballsMoved = false;

        if (now.Ball == Controls.NoBall)
        {
            CueSprite.Show(new YPoint(5, 40), new YVector(0, 150), isOurs);
            PoolAimer.ClearAim();

            return;
        }

        var tip = Controls.TipOf(now.Cue, now.Pull);
        var place = Vectors.Add(_handler.GetPool().Engine.Now.Balls[now.Ball].Place, tip);
        var tipPoint = new YPoint(Pixels(place.X), Pixels(place.Y));
        var line = new YVector(Pixels(now.Cue.X), Pixels(now.Cue.Y));

        if (isOurs)
        {
            CueSprite.Show(tipPoint, line, isOurs: true);
            PoolAimer.ComputeAim(now.Ball, tip);
        }
        else
        {
            PoolAimer.ClearAim();

            if (isSameShot)
            {
                CueSprite.GlideTo(tipPoint, line);
            }
            else
            {
                CueSprite.Show(tipPoint, line, isOurs: false);
            }
        }
    }

    private static float Pixels(int raw) => Fixed.FromRaw(raw).ToFloat();

    /// <summary>A ball in our hand is drawn there, over the others.</summary>
    private void ShowCarried(int ball, Vec at)
    {
        var before = _carried;
        _carried = ball;

        if (before != ball && before != Controls.NoBall)
        {
            ShowBall(before, BallView.Whole);
            BallSprites[before].SetLayer(20);
        }

        if (ball != Controls.NoBall)
        {
            BallSprites[ball].SetCenter(at.X >> 16, at.Y >> 16);

            if (before != ball)
            {
                BallSprites[ball].SetLayer(40);
            }
        }
    }

    /// <summary>The component is part of the game area.</summary>
    internal bool Holds(YahooComponent component)
    {
        for (var part = component; part is not null; part = part.Parent)
        {
            if (part == this)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Builds the seat bar.</summary>
    private void CreateTopBar()
    {
        var bar = new YahooControl(0);

        Seat0Bar = new YahooControl(0);
        Arrow1 = new ArrowControl(1, 14, 20);
        Seat0Bar.Add(Arrow1, 17, 0, 0, 1, 1, 0, 0);
        var sit0 = _handler.GetSitContainer(0);
        Seat0Bar.Add(sit0, 17, 0, 0, 1, 1, 1, 0);
        Seat0Bar.Add(new YahooLabel(), 17, 0, 0, 1, 1, 2, 0);
        _groupImage0 = new BallImage(null, 20, 20);
        Seat0Bar.Add(_groupImage0, 17, 0, 0, 1, 1, 3, 0);
        Seat0Bar.SetBackColor(_barColor);
        bar.Add(Seat0Bar, 17, 2, 2, 1, 1, 0, 0, 1, 1, 1, 1);

        Arrow2 = new ArrowControl(1, 14, 20);
        _groupImage1 = new BallImage(null, 20, 20);
        Seat1Bar = new YahooControl(0);
        Seat1Bar.SetBackColor(_barColor);

        if (_handler.SitCount == 2)
        {
            Seat1Bar.Add(Arrow2, 13, 0, 0, 1, 1, 0, 0);
            var sit1 = _handler.GetSitContainer(1);
            Seat1Bar.Add(new YahooLabel(), 13, 0, 0, 1, 1, 1, 0);
            Seat1Bar.Add(sit1, 13, 0, 0, 1, 1, 2, 0);
            Seat1Bar.Add(_groupImage1, 13, 0, 0, 1, 1, 3, 0);
            TimeBar = new YahooControl(0);
            TimeBar.SetBackColor(_barColor);
            TimeBar.Add(TimeLabel, 10, 2, 2, 1, 1, 0, 0);

            if (_handler.HaveInitialTimePerMove())
            {
                bar.Add(TimeBar, 13, 0, 0, 1, 1, 1, 0, 0, 0, 0, 0);
            }
        }
        else
        {
            _resetButton = new YahooButton(_handler.LookupString(TextId.Reset));
            Seat1Bar = new YahooControl(2);
            Seat1Bar.SetBackColor(_barColor);
            Seat1Bar.Add(new YahooComponent(), 0);
            Seat1Bar.Add(_resetButton, 1);
        }

        bar.Add(Seat1Bar, 13, 2, 2, 1, 1, 2, 0, 1, 1, 1, 1);
        Add(bar, 10, 2, 2, 2, 1, 0, 0);
    }

    /// <summary>Shows the pull on the power bar.</summary>
    public void PullCue(int power) => _powerBar.SetPower(power);

    /// <summary>The area's own background colour.</summary>
    public void SetBackColor() => base.SetBackColor(_backgroundColor);

    /// <summary>The bars' colours from the table colour.</summary>
    public void SetTableColor(RgbColor? color)
    {
        if (color is null)
        {
            return;
        }

        _backgroundColor = RgbColor.Blend(color, RgbColor.Black, 0.55F);
        _barColor = RgbColor.Blend(color, RgbColor.White, 0.28F);
        _sideBarColor = RgbColor.Blend(color, RgbColor.White, 0.42F);
        base.SetBackColor(_backgroundColor);
        Seat0Bar?.SetBackColor(_barColor);
        Seat1Bar?.SetBackColor(_barColor);
        TimeBar?.SetBackColor(_barColor);
        SideBar?.SetBackColor(_sideBarColor);
        Invalidate();
    }

    private void SetGroupImage(int seat, PixelImage? image)
    {
        if (seat == 0)
        {
            _groupImage0.SetImage(image);
        }
        else
        {
            _groupImage1.SetImage(image);
        }
    }

    private void CreateBallSprites()
    {
        var balls = _handler.GetPool().Balls;
        BallSprites = new BallSprite[balls.Length];

        foreach (var ball in balls)
        {
            BallSprites[ball.Index] = new BallSprite(ball);
        }
    }

    /// <summary><paramref name="image"/> with <paramref name="overlay"/> (a number) at (5, 3).</summary>
    private void SetGroupImage(int seat, PixelImage? image, PixelImage? overlay)
    {
        if (overlay is null)
        {
            SetGroupImage(seat, image);
            return;
        }

        if (seat == 0)
        {
            _groupImage0.SetImage(image);
            _groupImage0.SetOverlayImage(overlay, 5, 3);
        }
        else
        {
            _groupImage1.SetImage(image);
            _groupImage1.SetOverlayImage(overlay, 5, 3);
        }
    }

    /// <summary>The groups: 1024 seat 0 solids, 2048 seat 0 stripes, else none.</summary>
    public void ShowGroups(BallGroup group0)
    {
        if (group0 == BallGroup.Solids)
        {
            _groupImage0.SetImage(YahooPoolImageList.LoadImages().SolidsIcon);
            _groupImage1.SetImage(YahooPoolImageList.LoadImages().StripesIcon);
        }
        else if (group0 == BallGroup.Stripes)
        {
            _groupImage0.SetImage(YahooPoolImageList.LoadImages().StripesIcon);
            _groupImage1.SetImage(YahooPoolImageList.LoadImages().SolidsIcon);
        }
        else
        {
            _groupImage0.SetImage(null);
            _groupImage1.SetImage(null);
        }
    }

    /// <summary>9-ball: shows the numbers of the object balls.</summary>
    public void ShowNumbers()
    {
        for (var ballIndex = 1; ballIndex < BallSprites.Length; ballIndex++)
        {
            BallSprites[ballIndex].ShowNumber();
        }
    }

    /// <summary>Hides the numbers of the balls on the table.</summary>
    public void HideNumbers()
    {
        for (var ballIndex = 0; ballIndex < BallSprites.Length; ballIndex++)
        {
            if (!BallSprites[ballIndex].GetInSlot())
            {
                BallSprites[ballIndex].HideNumber();
            }
        }
    }
}
