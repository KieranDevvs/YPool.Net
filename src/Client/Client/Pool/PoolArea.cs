using YPool.Client.Awt;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.PoolArea</c>: the table window's game area: the seat bar on top (turn arrows, the seat panels, the
/// players' groups, the shot clock; at a training table a Reset button), the <see cref="PoolAimer"/> (the table and
/// its balls), and the side column with the <see cref="English"/> control and the <see cref="PowerBar"/>. Owns the
/// <see cref="BallSprite"/>s and the <see cref="CueSprite"/>, and turns mouse input into aiming, ball in hand and
/// pocket calls for the <see cref="IPoolAreaHandler"/>.
/// </summary>
public class PoolArea : YahooControl
{
    /// <summary>Java <c>pa_b</c>: labels next to the seat panels (1 and 2 are used, empty).</summary>
    public readonly YahooLabel?[] SeatLabels;

    /// <summary>Java <c>pa_c</c> (never filled).</summary>
    public readonly YahooButton?[] Buttons;

    /// <summary>Java <c>poolAimer</c>.</summary>
    public PoolAimer PoolAimer;

    /// <summary>Java <c>english</c>.</summary>
    public English English;

    /// <summary>Java <c>powerBar</c>.</summary>
    private readonly PowerBar _powerBar;

    /// <summary>Java <c>arrow1</c> / <c>arrow2</c>: whose turn it is.</summary>
    public ArrowControl Arrow1 = null!;
    public ArrowControl Arrow2 = null!;

    /// <summary>Java <c>j</c>: seat 0's bar (arrow, seat panel, label, group).</summary>
    public YahooControl Seat0Bar = null!;

    /// <summary>Java <c>k</c>: seat 1's bar, or at a training table the cards blank / Reset button.</summary>
    public YahooControl Seat1Bar = null!;

    /// <summary>Java <c>l</c>: the shot clock's bar (two seats only).</summary>
    public YahooControl? TimeBar;

    /// <summary>Java <c>m</c>: the side column (english and power bar).</summary>
    public YahooControl SideBar;

    /// <summary>Java <c>btnReset</c>.</summary>
    private YahooComponent? _resetButton;

    /// <summary>Java <c>ballImage1</c> / <c>ballImage2</c>: each seat's group (or the ball to hit).</summary>
    private BallImage _groupImage0 = null!;
    private BallImage _groupImage1 = null!;

    /// <summary>Java <c>pa_u</c> (never shown).</summary>
    public YahooLabel StatusLabel;

    /// <summary>Java <c>handler</c>.</summary>
    private readonly IPoolAreaHandler _handler;

    /// <summary>Java <c>pa_w</c> / <c>pa_x</c> / <c>pa_y</c>: the area's background, the seat bars', the side column's.</summary>
    private JColor _backgroundColor;
    private JColor _barColor;
    private JColor _sideBarColor;

    /// <summary>Java <c>lblTime</c>: the shot clock.</summary>
    public YahooLabel TimeLabel;

    /// <summary>Java <c>ballSprite</c>, by ball index.</summary>
    public BallSprite[] BallSprites = [];

    /// <summary>Java <c>slot</c>: the pockets.</summary>
    private readonly Pocket[] _slots;

    /// <summary>Java <c>pa_B</c> / <c>pa_C</c>: the called pocket.</summary>
    public int SelectedSlot;
    public bool SlotSelected;

    /// <summary>Java <c>pa_D</c>: a ball is being placed (ball in hand: pressed on it, not yet released).</summary>
    public bool PlacingBall;

    /// <summary>Java <c>pa_E</c>: the ball being placed.</summary>
    public BallSprite? PlacedBall;

    /// <summary>Java <c>pa_F</c>: the cue ball last clicked.</summary>
    public BallSprite? ClickedBall;

    /// <summary>Java <c>pa_G</c>: the ball the cue is on.</summary>
    public BallSprite? CueBall;

    /// <summary>Java <c>pa_H</c>: the cue has no ball.</summary>
    public bool NoCueBall;

    /// <summary>Java <c>cueSprite</c>.</summary>
    public CueSprite CueSprite;

    /// <summary>Java <c>pa_J</c>: the balls exist (<see cref="InitializeBalls"/> ran): input is handled.</summary>
    public bool Ready;

    public PoolArea(IPoolAreaHandler handler)
        : base(0)
    {
        SeatLabels = new YahooLabel?[4];
        Buttons = new YahooButton?[3];

        _backgroundColor = new JColor(0, 51, 0);
        _barColor = new JColor(97, 143, 97);
        _sideBarColor = new JColor(124, 179, 124);

        TimeLabel = new YahooLabel("00:00", YahooLabel.AlignCenter, 60);
        SelectedSlot = -1;
        _handler = handler;

        CreateTopBar();
        English = new English();
        English.SetCaption(_handler.LookupString(0x66501338));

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
        _slots = (Pocket[])_handler.GetPool().GetProperty("SLOTS")!;
    }

    /// <summary>The power bar (for tests).</summary>
    public PowerBar PowerBar => _powerBar;

    /// <summary>The training table's Reset button (null with two seats).</summary>
    public YahooComponent? ResetButton => _resetButton;

    /// <summary>The group images (for tests).</summary>
    public BallImage GroupImage0 => _groupImage0;

    public BallImage GroupImage1 => _groupImage1;

    /// <summary>Java <c>_c</c>: training table: hides the Reset button (card 0, blank).</summary>
    public void HideResetButton() => Seat1Bar.ShowCard(0);

    public void Activate()
    {
        CueSprite.SetActive(true);
        English.SetActive(true);
    }

    /// <summary>
    /// Java <c>cc</c>: a left press on the table at (x, y) (aimer pixels): on a cue ball that may get the cue, puts the
    /// cue on it; on a ball in hand, picks it up; on a pocket, calls it.
    /// </summary>
    public bool HandleMouseDown(JEvent uiEvent, int x, int y)
    {
        if (_handler.GetPool().CurrentState != 0)
        {
            return true;
        }

        for (var ballIndex = 0; ballIndex < BallSprites.Length; ballIndex++)
        {
            if (!BallSprites[ballIndex].IsMoving() && BallSprites[ballIndex].ContainsPoint(x, y))
            {
                if (CueSprite.IsActive() && !CueSprite.IsGrabbed() && !BallSprites[ballIndex].GetInSlot()
                    && _handler.GetPool().IsWhiteBall(BallSprites[ballIndex].Ball))
                {
                    ClickedBall = BallSprites[ballIndex];
                    SetCueBall(ClickedBall);
                    ShowCue();
                    _handler.ShowTurnHint();
                }

                if (CueSprite.IsActive() && !CueSprite.IsPulled() && !PlacingBall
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
            if (_slots[slotIndex].Captures(PoolMath.IntToFixed(x), PoolMath.IntToFixed(y)))
            {
                _handler.SetSlot(slotIndex);
                return true;
            }
        }

        PoolAimer?.RequestUpdate();

        return true;
    }

    /// <summary>Java <c>dc</c>: a left release: drops a ball in hand (where allowed: tells the handler; else it goes back).</summary>
    public bool HandleMouseUp(JEvent uiEvent, int x, int y)
    {
        if (PlacingBall)
        {
            if (_handler.GetPool().CanUpdatePlacedBall(_handler.GetMySitIndex(), PlacedBall!.GetIndex(),
                    PoolMath.IntToFixed(x), PoolMath.IntToFixed(y)))
            {
                _handler.UpdatePlacedBall(PlacedBall.GetIndex(), PoolMath.IntToFixed(x), PoolMath.IntToFixed(y));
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

    public override bool OnActionEvent(JEvent e, object? arg)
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
            if (Equals(e.Argument, "releasePowerbar"))
            {
                ReleasePowerBar();
            }
            else if (Equals(e.Argument, "pullCue"))
            {
                PullCue(e.Modifiers);

                if (_handler.GetPullHintPending())
                {
                    _handler.ShowMessage(_handler.LookupString(0x66501243));
                    _handler.SetPullHintPending(false);
                }
            }
            else if (Equals(e.Argument, "strike"))
            {
                _handler.Strike();
            }

            return true;
        }

        return false;
    }

    public override bool OnKeyPress(JEvent e, int key) => false;

    public override bool OnMouseDown(JEvent e, int x, int y)
    {
        if (!Ready)
        {
            return true;
        }

        return e.Modifiers == 4 ? HandleRightMouseDown(e, x, y) : HandleMouseDown(e, x, y);
    }

    public override bool OnMouseDrag(JEvent e, int x, int y)
    {
        if (!Ready)
        {
            return true;
        }

        if (PlacingBall)
        {
            PlacedBall!.SetCenter(x, y);
        }

        PoolAimer?.RequestUpdate();

        return true;
    }

    public override bool OnMouseMove(JEvent e, int x, int y) => false;

    public override bool OnMouseUp(JEvent e, int x, int y)
    {
        if (!Ready)
        {
            return true;
        }

        return e.Modifiers == 4 ? HandleRightMouseUp(e, x, y) : HandleMouseUp(e, x, y);
    }

    /// <summary>
    /// Java <c>fc</c>: the game moved ball <paramref name="index"/>: <paramref name="command"/> 1 moved, 0 back on the
    /// table, 2 pocketed (16.16 coordinates).
    /// </summary>
    public void SetBallPosition(int index, int command, int x, int y, YVector? roll, Vel? spin)
    {
        var sprite = BallSprites[index];

        switch (command)
        {
            case 1:
                sprite.SetActive(true);
                sprite.MoveTo(x, y, roll, spin);
                break;

            case 0:
                sprite.PlaceAt(x, y, roll, spin);
                break;

            case 2:
                sprite.DropInto(x, y);
                _handler.HandleCollision(4);
                break;
        }
    }

    /// <summary>
    /// Java <c>gc</c>: the game's balls exist (the handler's <c>rd</c>): makes the sprites, gives them and the cue to
    /// the aimer, shows the groups and the called pocket.
    /// </summary>
    /// <summary>Motion smoothing (not in Java): draws the balls the latest engine step moved part-way there.</summary>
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

        if (_handler.GetPool().Type0 != 0)
        {
            ShowGroups(_handler.GetPool().Type0);
        }

        var slot = _handler.GetPool().GetSelectedSlot();

        if (slot is not null && PoolAimer is not null)
        {
            PoolAimer.ShowArrow((int)PoolMath.FixedToFloat(slot.X), (int)PoolMath.FixedToFloat(slot.Y));
        }

        BallSprite.HideInSlot = _handler.IsSmallWindows();
        Ready = true;
    }

    public PoolAimer GetPoolAimer() => PoolAimer;

    /// <summary>Java <c>hc</c>: a ball was placed (ball in hand); if it's my shot, the cue comes back.</summary>
    public void BallPlaced(PoolBall ball)
    {
        SetBallPosition(ball.Index, 0, ball.X, ball.Y, null, null);

        if (_handler.IsMyTurn() && CueSprite.GetSelectedBall() is not null)
        {
            Activate();
            ShowCue();
        }
    }

    public void HideCue() => CueSprite.SetVisible(false);

    /// <summary>Java <c>ic</c>: builds the seat bar.</summary>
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

        if (_handler.GetSitCount() == 2)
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
            _resetButton = new YahooButton(_handler.LookupString(0x665012b5));
            Seat1Bar = new YahooControl(2);
            Seat1Bar.SetBackColor(_barColor);
            Seat1Bar.Add(new YahooComponent(), 0);
            Seat1Bar.Add(_resetButton, 1);
        }

        bar.Add(Seat1Bar, 13, 2, 2, 1, 1, 2, 0, 1, 1, 1, 1);
        Add(bar, 10, 2, 2, 2, 1, 0, 0);
    }

    /// <summary>Java <c>kc</c>: a right press on a ball points the cue at it.</summary>
    public bool HandleRightMouseDown(JEvent uiEvent, int x, int y)
    {
        for (var ballIndex = 0; ballIndex < BallSprites.Length; ballIndex++)
        {
            if (BallSprites[ballIndex].IsMoving() || !BallSprites[ballIndex].ContainsPoint(x, y) || !CueSprite.IsActive()
                || CueSprite.IsGrabbed() || BallSprites[ballIndex].GetInSlot())
            {
                continue;
            }

            CueSprite.AimTowards(new YPoint(BallSprites[ballIndex].Ball.FloatX, BallSprites[ballIndex].Ball.FloatY));

            break;
        }

        return false;
    }

    /// <summary>Java <c>lc</c>.</summary>
    public bool HandleRightMouseUp(JEvent uiEvent, int x, int y) => false;

    public override void Layout()
    {
        base.Layout();
        English.SetArea(this);
    }

    /// <summary>Java <c>oc</c>: puts the cue on the last cue ball (if it may still have it), or on the default one.</summary>
    public void SelectCueBall()
    {
        if (CueBall is not null && !CueBall.GetInSlot() && _handler.GetPool().IsWhiteBall(CueBall.Ball))
        {
            SetCueBall(CueBall);
            return;
        }

        SetCueBall(null);
    }

    /// <summary>Java <c>pc</c>: puts the cue on <paramref name="sprite"/> (the setup's cue ball when the setup insists).</summary>
    public void SetCueBall(BallSprite? sprite)
    {
        var setup = _handler.GetPool().Rules;
        var target = sprite;

        if (setup.RestrictsBreakPlacement())
        {
            var white = setup.GetWhiteBall()!;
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

    /// <summary>Java <c>pullCue</c>: shows the pull on the power bar.</summary>
    public void PullCue(int power) => _powerBar.SetPower(power);

    /// <summary>Java <c>qc</c>: shows ball <paramref name="ballIndex"/> (the ball to hit, 9-ball) in <paramref name="seat"/>'s group image.</summary>
    public void ShowTargetBall(int seat, int ballIndex)
    {
        if (ballIndex != -1)
        {
            var sprite = BallSprites[ballIndex];
            SetGroupImage(seat, sprite.BaseImage, sprite.NumberImage);
        }
    }

    /// <summary>Java <c>releasePowerbar</c>.</summary>
    public void ReleasePowerBar()
    {
        _powerBar.Reset();
        GetContainer()!.RequestUpdate();
    }

    /// <summary>Java <c>sc</c>: pocket <paramref name="slot"/> was called: shows the arrow over it.</summary>
    public void SelectSlot(int slot)
    {
        SelectedSlot = slot;
        SlotSelected = true;
        var selected = _handler.GetPool().GetSelectedSlot();

        if (selected is not null && PoolAimer is not null)
        {
            PoolAimer.ShowArrow((int)PoolMath.FixedToFloat(selected.X), (int)PoolMath.FixedToFloat(selected.Y));
        }
    }

    /// <summary>Java <c>setBackColor()</c>: the area's own background colour.</summary>
    public void SetBackColor() => base.SetBackColor(_backgroundColor);

    /// <summary>Java <c>setTableColor</c>: the bars' colours from the table colour.</summary>
    public void SetTableColor(JColor? color)
    {
        if (color is null)
        {
            return;
        }

        _backgroundColor = Blend(color, JColor.Black, 0.55F);
        _barColor = Blend(color, JColor.White, 0.28F);
        _sideBarColor = Blend(color, JColor.White, 0.42F);
        base.SetBackColor(_backgroundColor);
        Seat0Bar?.SetBackColor(_barColor);
        Seat1Bar?.SetBackColor(_barColor);
        TimeBar?.SetBackColor(_barColor);
        SideBar?.SetBackColor(_sideBarColor);
        Invalidate();
    }

    private static JColor Blend(JColor color, JColor color1, float value)
    {
        var amount = value;

        if (amount < 0.0F)
        {
            amount = 0.0F;
        }

        if (amount > 1.0F)
        {
            amount = 1.0F;
        }

        var red = (int)(color.RedChannel * (1.0F - amount) + color1.RedChannel * amount);
        var green = (int)(color.GreenChannel * (1.0F - amount) + color1.GreenChannel * amount);
        var blue = (int)(color.BlueChannel * (1.0F - amount) + color1.BlueChannel * amount);

        return new JColor(red, green, blue);
    }

    /// <summary>Java <c>swapArrow</c>: the turn arrow points at <paramref name="seat"/>; the english is reset.</summary>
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

    /// <summary>Java <c>tc</c>.</summary>
    public void SetGroupImage(int seat, JImage? image)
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

    /// <summary>Java <c>Ub</c>.</summary>
    private void CreateBallSprites()
    {
        var balls = _handler.GetPool().Balls;
        BallSprites = new BallSprite[balls.Length];

        foreach (var ball in balls)
        {
            BallSprites[ball.Index] = new BallSprite(ball);
        }
    }

    /// <summary>Java <c>uc</c>: <paramref name="image"/> with <paramref name="overlay"/> (a number) at (5, 3).</summary>
    public void SetGroupImage(int seat, JImage? image, JImage? overlay)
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

    /// <summary>Java <c>vc</c>: the groups: 1024 seat 0 solids, 2048 seat 0 stripes, else none.</summary>
    public void ShowGroups(int type0)
    {
        if (type0 == 1024)
        {
            _groupImage0.SetImage(YahooPoolImageList.LoadImages().SolidsIcon);
            _groupImage1.SetImage(YahooPoolImageList.LoadImages().StripesIcon);
        }
        else if (type0 == 2048)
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

    /// <summary>Java <c>wc</c>: 9-ball: shows the numbers of the object balls.</summary>
    public void ShowNumbers()
    {
        for (var ballIndex = 1; ballIndex < BallSprites.Length; ballIndex++)
        {
            BallSprites[ballIndex].ShowNumber();
        }
    }

    /// <summary>Java <c>xc</c>: every ball is painted.</summary>
    public void ActivateBalls()
    {
        foreach (var element in BallSprites)
        {
            element.SetActive(true);
        }
    }

    /// <summary>Java <c>Yb</c>: hides the numbers of the balls on the table.</summary>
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

    /// <summary>Java <c>yc</c>: a fresh cue on its ball, shown.</summary>
    public void ShowCue()
    {
        CueSprite.ResetPosition();
        CueSprite.SetVisible(true);
    }

    /// <summary>Java <c>zc</c>: training table: shows the Reset button (card 1).</summary>
    public void ShowResetButton() => Seat1Bar.ShowCard(1);
}
