using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// The table window's game area: the seat bar on top (turn arrows, the seat panels, the
/// players' groups, the shot clock; at a training table a Reset button), the <see cref="PoolAimer"/> (the table and
/// its balls), and the side column with the <see cref="English"/> control and the <see cref="PowerBar"/>. Owns the
/// <see cref="BallSprite"/>s and the <see cref="CueSprite"/>, and turns mouse input into aiming, ball in hand and
/// pocket calls for the <see cref="IPoolAreaHandler"/>.
/// </summary>
public class PoolArea : YahooControl
{
    /// <summary>Labels next to the seat panels (1 and 2 are used, empty).</summary>
    public readonly YahooLabel?[] SeatLabels;

    /// <summary>Buttons (never filled).</summary>
    public readonly YahooButton?[] Buttons;

    public PoolAimer PoolAimer;

    public English English;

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

    /// <summary>A status label (never shown).</summary>
    public YahooLabel StatusLabel;

    private readonly IPoolAreaHandler _handler;

    /// <summary>The area's background, the seat bars', the side column's.</summary>
    private RgbColor _backgroundColor;
    private RgbColor _barColor;
    private RgbColor _sideBarColor;

    /// <summary>The shot clock.</summary>
    public YahooLabel TimeLabel;

    /// <summary>The ball sprites, by ball index.</summary>
    public BallSprite[] BallSprites = [];

    /// <summary>The pockets.</summary>
    private readonly Pocket[] _slots;

    /// <summary>The called pocket.</summary>
    public int SelectedSlot;
    public bool SlotSelected;

    /// <summary>A ball is being placed (ball in hand: pressed on it, not yet released).</summary>
    public bool PlacingBall;

    /// <summary>The ball being placed.</summary>
    public BallSprite? PlacedBall;

    /// <summary>The cue ball last clicked.</summary>
    public BallSprite? ClickedBall;

    /// <summary>The ball the cue is on.</summary>
    public BallSprite? CueBall;

    /// <summary>The cue has no ball.</summary>
    public bool NoCueBall;

    public CueSprite CueSprite;

    /// <summary>The balls exist (<see cref="InitializeBalls"/> ran): input is handled.</summary>
    public bool Ready;

    public PoolArea(IPoolAreaHandler handler)
        : base(0)
    {
        SeatLabels = new YahooLabel?[4];
        Buttons = new YahooButton?[3];

        _backgroundColor = new RgbColor(0, 51, 0);
        _barColor = new RgbColor(97, 143, 97);
        _sideBarColor = new RgbColor(124, 179, 124);

        TimeLabel = new YahooLabel("00:00", TextAlignment.Center, 60);
        SelectedSlot = -1;
        _handler = handler;

        CreateTopBar();
        English = new English();
        English.SetCaption(_handler.LookupString(TextId.English));

        if (_handler.IsSmallWindows())
        {
            PoolAimer = new PoolAimer(handler, false);
            Add(PoolAimer, 13, 0, 0, 2, 9, 0, 1, 0, 1, 1, 1);
            SideBar = new YahooControl(0);
            _powerBar = new PowerBar(handler);
            SideBar.Add(_powerBar, 17, 3, 3, 1, 1, 0, 1);
            SideBar.SetBackColor(_sideBarColor);
            Add(SideBar, 17, 3, 3, 1, 10, 2, 0, 1, 0, 1, 1);
            StatusLabel = new YahooLabel("");
        }
        else
        {
            PoolAimer = new PoolAimer(handler, true);
            Add(PoolAimer, 13, 0, 0, 2, 9, 0, 1, 0, 1, 1, 1);

            SideBar = new YahooControl(0);
            SideBar.Add(English, 18, 0, 0, 1, 1, 0, 0);
            English.SetVisible(true);
            _powerBar = new PowerBar(handler);
            SideBar.Add(_powerBar, 17, 3, 3, 1, 1, 0, 1);
            SideBar.SetBackColor(_sideBarColor);
            Add(SideBar, 17, 3, 3, 1, 10, 2, 0, 1, 0, 1, 1);

            StatusLabel = new YahooLabel("");
        }

        CueSprite = new CueSprite(this, PoolAimer, _handler, 120, 10);
        Touch = new TouchCueGestures(this, _handler);
        _powerBar.Touch = Touch;
        _slots = _handler.GetPool().Context.Geometry.Pockets;
    }

    /// <summary>Aiming and shooting with a finger.</summary>
    public TouchCueGestures Touch { get; }

    /// <summary>The power bar (for tests).</summary>
    public PowerBar PowerBar => _powerBar;

    /// <summary>The training table's Reset button (null with two seats).</summary>
    public YahooComponent? ResetButton => _resetButton;

    /// <summary>The group images (for tests).</summary>
    public BallImage GroupImage0 => _groupImage0;

    public BallImage GroupImage1 => _groupImage1;

    /// <summary>Training table: hides the Reset button (card 0, blank).</summary>
    public void HideResetButton() => Seat1Bar.ShowCard(0);

    public void Activate()
    {
        CueSprite.SetActive(true);
        English.SetActive(true);
    }

    /// <summary>
    /// A left press on the table at (x, y) (aimer pixels): on a cue ball that may get the cue, puts the
    /// cue on it; on a ball in hand, picks it up; on a pocket, calls it.
    /// </summary>
    public bool HandleMouseDown(MouseEvent uiEvent, int x, int y)
    {
        if (_handler.GetPool().Phase != GamePhase.Aiming)
        {
            return true;
        }

        for (var ballIndex = 0; ballIndex < BallSprites.Length; ballIndex++)
        {
            if (!BallSprites[ballIndex].IsMoving && BallSprites[ballIndex].ContainsPoint(x, y))
            {
                if (CueSprite.IsActive && !CueSprite.IsGrabbed && !BallSprites[ballIndex].GetInSlot()
                    && _handler.GetPool().IsWhiteBall(BallSprites[ballIndex].Ball))
                {
                    ClickedBall = BallSprites[ballIndex];
                    SetCueBall(ClickedBall);
                    ShowCue();
                    _handler.ShowTurnHint();
                }

                if (CueSprite.IsActive && !CueSprite.IsPulled && !PlacingBall
                    && _handler.GetPool().CanPlaceBall(BallSprites[ballIndex].Ball))
                {
                    HideCue();
                    Deactivate();
                    PlacedBall = BallSprites[ballIndex];
                    PlacedBall.SetLayer(40);
                    PoolAimer?.RepaintAim();
                    PlacingBall = true;
                }
            }
        }

        for (var slotIndex = 0; slotIndex < _slots.Length; slotIndex++)
        {
            if (_slots[slotIndex].Captures(Fixed.FromInt(x), Fixed.FromInt(y)))
            {
                _handler.SetSlot(slotIndex);
                return true;
            }
        }

        PoolAimer?.RequestUpdate();

        return true;
    }

    /// <summary>A left release: drops a ball in hand (where allowed: tells the handler; else it goes back).</summary>
    public bool HandleMouseUp(MouseEvent uiEvent, int x, int y)
    {
        if (PlacingBall)
        {
            if (_handler.GetPool().CanUpdatePlacedBall(_handler.MySitIndex, PlacedBall!.Index,
                    Fixed.FromInt(x), Fixed.FromInt(y)))
            {
                _handler.UpdatePlacedBall(PlacedBall.Index, Fixed.FromInt(x), Fixed.FromInt(y));
            }
            else
            {
                PlacedBall.SyncPosition();
                Activate();
                ShowCue();
            }

            PlacingBall = false;
            PlacedBall.SetLayer(20);
            PoolAimer?.RepaintAim();
        }

        return false;
    }

    public void Deactivate()
    {
        CueSprite.SetActive(false);
        English.SetActive(false);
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

        if (e.Target == CueSprite)
        {
            if (Equals(e.Argument, CueSprite.ReleasePowerBarAction))
            {
                ReleasePowerBar();
            }
            else if (Equals(e.Argument, CueSprite.PullCueAction))
            {
                PullCue(e.Amount);

                if (_handler.PullHintPending)
                {
                    _handler.ShowMessage(_handler.LookupString(TextId.PressSpaceToShoot));
                    _handler.PullHintPending = false;
                }
            }
            else if (Equals(e.Argument, CueSprite.StrikeAction))
            {
                _handler.Strike();
            }

            return true;
        }

        return false;
    }

    public override bool OnKeyPress(KeyEvent e) => false;

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (!Ready)
        {
            return true;
        }

        if (e.IsTouch && Touch.Down(e, x, y))
        {
            return true;
        }

        return e.Modifiers == ModifierKeys.Meta ? HandleRightMouseDown(e, x, y) : HandleMouseDown(e, x, y);
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (!Ready)
        {
            return true;
        }

        if (Touch.IsActive)
        {
            Touch.Drag(e, x, y);

            return true;
        }

        if (PlacingBall)
        {
            PlacedBall!.SetCenter(x, y);
        }

        PoolAimer?.RequestUpdate();

        return true;
    }

    public override bool OnMouseMove(MouseEvent e) => false;

    public override bool OnMouseUp(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (!Ready)
        {
            return true;
        }

        if (Touch.IsActive)
        {
            Touch.Up(e, x, y);

            return true;
        }

        return e.Modifiers == ModifierKeys.Meta ? HandleRightMouseUp(e, x, y) : HandleMouseUp(e, x, y);
    }

    /// <summary>
    /// The game moved ball <paramref name="index"/>: <paramref name="command"/> 1 moved, 0 back on the
    /// table, 2 pocketed (16.16 coordinates).
    /// </summary>
    public void SetBallPosition(int index, BallPositionKind command, Fixed x, Fixed y, YVector? roll, Vel? spin)
    {
        var sprite = BallSprites[index];

        switch (command)
        {
            case BallPositionKind.Moved:
                sprite.SetActive(true);
                sprite.MoveTo(x, y, roll, spin);
                break;

            case BallPositionKind.Placed:
                sprite.PlaceAt(x, y, roll, spin);
                break;

            case BallPositionKind.Pocketed:
                sprite.DropInto(x, y);
                _handler.HandleCollision(CollisionKind.Pocket);
                break;
        }
    }

    /// <summary>
    /// The game's balls exist (the table's state was loaded): makes the sprites, gives them and the cue to
    /// the aimer, shows the groups and the called pocket.
    /// </summary>
    /// <summary>Motion smoothing (not in the original): draws the balls the latest engine step moved part-way there.</summary>
    public void SmoothBalls(long currentStep, float alpha)
    {
        foreach (var sprite in BallSprites)
        {
            sprite.Smooth(currentStep, alpha);
        }
    }

    public void InitializeBalls()
    {
        CreateBallSprites();

        if (PoolAimer is not null)
        {
            PoolAimer.AddBalls(BallSprites);
            PoolAimer.SetCueSprite(CueSprite);
        }

        if (_handler.GetPool().Group0 != BallGroup.None)
        {
            ShowGroups(_handler.GetPool().Group0);
        }

        var slot = _handler.GetPool().SelectedSlot;

        if (slot is not null && PoolAimer is not null)
        {
            PoolAimer.ShowArrow((int)slot.X.ToFloat(), (int)slot.Y.ToFloat());
        }

        BallSprite.HideInSlot = _handler.IsSmallWindows();
        Ready = true;
    }

    /// <summary>A ball was placed (ball in hand); if it's my shot, the cue comes back.</summary>
    public void BallPlaced(PoolBall ball)
    {
        SetBallPosition(ball.Index, BallPositionKind.Placed, ball.X, ball.Y, null, null);

        if (_handler.IsMyTurn() && CueSprite.GetSelectedBall() is not null)
        {
            Activate();
            ShowCue();
        }
    }

    public void HideCue() => CueSprite.SetVisible(false);

    /// <summary>Builds the seat bar.</summary>
    private void CreateTopBar()
    {
        var bar = new YahooControl(0);

        Seat0Bar = new YahooControl(0);
        Arrow1 = new ArrowControl(1, 14, 20);
        Seat0Bar.Add(Arrow1, 17, 0, 0, 1, 1, 0, 0);
        var sit0 = _handler.GetSitContainer(0);
        Seat0Bar.Add(sit0, 17, 0, 0, 1, 1, 1, 0);
        SeatLabels[1] = new YahooLabel();
        Seat0Bar.Add(SeatLabels[1]!, 17, 0, 0, 1, 1, 2, 0);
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
            SeatLabels[2] = new YahooLabel();
            Seat1Bar.Add(SeatLabels[2]!, 13, 0, 0, 1, 1, 1, 0);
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

    /// <summary>A right press on a ball points the cue at it.</summary>
    public bool HandleRightMouseDown(MouseEvent uiEvent, int x, int y)
    {
        for (var ballIndex = 0; ballIndex < BallSprites.Length; ballIndex++)
        {
            if (BallSprites[ballIndex].IsMoving || !BallSprites[ballIndex].ContainsPoint(x, y) || !CueSprite.IsActive
                || CueSprite.IsGrabbed || BallSprites[ballIndex].GetInSlot())
            {
                continue;
            }

            CueSprite.AimTowards(new YPoint(BallSprites[ballIndex].Ball.FloatX, BallSprites[ballIndex].Ball.FloatY));

            break;
        }

        return false;
    }

    public bool HandleRightMouseUp(MouseEvent uiEvent, int x, int y) => false;

    public override void Layout()
    {
        base.Layout();
        English.SetArea(this);
    }

    /// <summary>Puts the cue on the last cue ball (if it may still have it), or on the default one.</summary>
    public void SelectCueBall()
    {
        if (CueBall is not null && !CueBall.GetInSlot() && _handler.GetPool().IsWhiteBall(CueBall.Ball))
        {
            SetCueBall(CueBall);
            return;
        }

        SetCueBall(null);
    }

    /// <summary>Puts the cue on <paramref name="sprite"/> (the setup's cue ball when the setup insists).</summary>
    public void SetCueBall(BallSprite? sprite)
    {
        var setup = _handler.GetPool().Rules;
        var target = sprite;

        if (setup.RestrictsBreakPlacement())
        {
            var white = setup.WhiteBall!;
            target = BallSprites[white.Index];
        }

        CueBall = target;

        if (target is null)
        {
            NoCueBall = true;
            return;
        }

        CueSprite.SetSelectedBall(target.Ball);
    }

    /// <summary>Shows the pull on the power bar.</summary>
    public void PullCue(int power) => _powerBar.SetPower(power);

    /// <summary>Shows ball <paramref name="ballIndex"/> (the ball to hit, 9-ball) in <paramref name="seat"/>'s group image.</summary>
    public void ShowTargetBall(int seat, int ballIndex)
    {
        if (ballIndex != -1)
        {
            var sprite = BallSprites[ballIndex];
            SetGroupImage(seat, sprite.BaseImage, sprite.NumberImage);
        }
    }

    public void ReleasePowerBar()
    {
        _powerBar.Reset();
        GetContainer()!.RequestUpdate();
    }

    /// <summary>Pocket <paramref name="slot"/> was called: shows the arrow over it.</summary>
    public void SelectSlot(int slot)
    {
        SelectedSlot = slot;
        SlotSelected = true;
        var selected = _handler.GetPool().SelectedSlot;

        if (selected is not null && PoolAimer is not null)
        {
            PoolAimer.ShowArrow((int)selected.X.ToFloat(), (int)selected.Y.ToFloat());
        }
    }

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

    /// <summary>The turn arrow points at <paramref name="seat"/>; the english is reset.</summary>
    public void SwapArrow(int seat)
    {
        if (seat == 0)
        {
            Arrow1.SetVisible(true);
            Arrow2.SetVisible(false);
        }
        else
        {
            Arrow2.SetVisible(true);
            Arrow1.SetVisible(false);
        }

        English.Reset();
    }

    public void SetGroupImage(int seat, PixelImage? image)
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
    public void SetGroupImage(int seat, PixelImage? image, PixelImage? overlay)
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

    /// <summary>Every ball is painted.</summary>
    public void ActivateBalls()
    {
        foreach (var element in BallSprites)
        {
            element.SetActive(true);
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

    /// <summary>A fresh cue on its ball, shown.</summary>
    public void ShowCue()
    {
        CueSprite.ResetPosition();
        CueSprite.SetVisible(true);
    }

    /// <summary>Training table: shows the Reset button (card 1).</summary>
    public void ShowResetButton() => Seat1Bar.ShowCard(1);
}
