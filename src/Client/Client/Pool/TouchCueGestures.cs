using System;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// The table under a finger, where the mouse's buttons aren't there to tell aiming from shooting. While it's our turn
/// to aim:
/// <list type="bullet">
/// <item>dragging anywhere on the cloth turns the cue around the cue ball, following the finger round it (by the
/// angle it sweeps, so the cue doesn't jump to the finger: further from the ball is finer);</item>
/// <item>dragging the cue itself turns it the same way when the drag goes across it, and pulls it back when the drag
/// goes along it: letting go shoots, and sliding back to where the drag started takes the shot back;</item>
/// <item>dragging down the power bar pulls the cue back too, and letting go shoots;</item>
/// <item>with the ball in hand, dragging the cue ball moves it (held just off the finger, so it can be seen);</item>
/// <item>a tap is a click (calling a pocket).</item>
/// </list>
/// The mouse keeps the original's controls; nothing here changes what a shot does, only how it's lined up.
/// </summary>
public sealed class TouchCueGestures(PoolArea area, IPoolAreaHandler handler)
{
    /// <summary>A finger moving less than this (aimer pixels) is a tap.</summary>
    private const float TapDistance = 8;

    /// <summary>How far a drag starting on the cue goes before it's taken as turning it or pulling it.</summary>
    private const float DecideDistance = 6;

    /// <summary>A finger this close to the cue ball's centre is on it (a ball is 14 pixels across: a finger is wider).</summary>
    private const float BallReach = 16;

    /// <summary>A finger this close to the cue's line is on the cue.</summary>
    private const float CueReach = 14;

    /// <summary>Closer than this to the cue ball the finger's angle round it is too jumpy to follow.</summary>
    private const float SteadyDistance = 14;

    /// <summary>Pulled less than this, letting go takes the shot back rather than playing a feather of one.</summary>
    private const float MinimumPull = 4;

    /// <summary>A drag along the cue pulls it this much further than the finger moves (the screen's edge is near).</summary>
    private const float PullGain = 1.25F;

    /// <summary>Dragging the power bar this far down pulls the cue all the way back.</summary>
    private const float PowerBarTravel = 110;

    /// <summary>Where the cue sits from the ball (its length: <see cref="CueSprite.AimAt(float, float, bool)"/> lays it towards a point).</summary>
    private const float AimRadius = 150;

    private enum Gesture
    {
        None,

        /// <summary>On the cue: turning or pulling, once it's moved far enough to tell.</summary>
        OnCue,
        Turn,
        Pull,
        PowerBar,
        Place,
    }

    private Gesture _gesture;
    private float _downX;
    private float _downY;
    private bool _moved;

    /// <summary>Turning: the finger's last angle round the ball, and the cue's angle.</summary>
    private double _fingerAngle;
    private double _cueAngle;

    /// <summary>Moving the ball in hand: from the finger to the ball's centre.</summary>
    private int _placeOffsetX;
    private int _placeOffsetY;

    /// <summary>A finger is on the table, or the power bar.</summary>
    public bool IsActive => _gesture != Gesture.None;

    private CueSprite Cue => area.CueSprite;

    /// <summary>The cue is ours to aim: our turn, on a ball on the table.</summary>
    private bool CanAim => handler.GetPool().Phase == GamePhase.Aiming && Cue.IsActive && Cue.IsVisible
        && Cue.SelectedBall is { InSlot: false };

    /// <summary>
    /// A finger went down on the table at (x, y) (aimer pixels). False when there's nothing to aim: the finger is a
    /// mouse, as it always was.
    /// </summary>
    public bool Down(MouseEvent mouse, int x, int y)
    {
        _downX = x;
        _downY = y;
        _moved = false;

        if (!CanAim)
        {
            return false;
        }

        var ball = Cue.SelectedBall!;
        Cue.RequestFocus(true);

        if (Distance(x, y, ball.FloatX, ball.FloatY) <= BallReach && !Cue.IsPulled && handler.GetPool().CanPlaceBall(ball))
        {
            var ballX = (int)Math.Round(ball.FloatX);
            var ballY = (int)Math.Round(ball.FloatY);
            area.HandleMouseDown(mouse, ballX, ballY);

            if (area.PlacingBall)
            {
                _gesture = Gesture.Place;
                _placeOffsetX = ballX - x;
                _placeOffsetY = ballY - y;

                return true;
            }
        }

        _gesture = IsOnCue(x, y) ? Gesture.OnCue : Gesture.Turn;

        if (_gesture == Gesture.Turn)
        {
            StartTurning(x, y);
        }

        return true;
    }

    /// <summary>The finger moved to (x, y).</summary>
    public void Drag(MouseEvent mouse, int x, int y)
    {
        var travelled = Distance(x, y, _downX, _downY);
        _moved |= travelled > TapDistance;

        switch (_gesture)
        {
            case Gesture.Place:
                area.PlacedBall!.SetCenter(x + _placeOffsetX, y + _placeOffsetY);
                area.PoolAimer.RequestUpdate();
                break;
            case Gesture.OnCue when travelled >= DecideDistance:
                Decide(x, y);
                Drag(mouse, x, y);
                break;
            case Gesture.Turn:
                Turn(x, y);
                break;
            case Gesture.Pull:
                Cue.PullTowards(x, y, PullGain);
                area.PoolAimer.RequestUpdate();
                break;
        }
    }

    /// <summary>The finger came up at (x, y).</summary>
    public void Up(MouseEvent mouse, int x, int y)
    {
        var gesture = _gesture;
        _gesture = Gesture.None;

        switch (gesture)
        {
            case Gesture.Place:
                area.HandleMouseUp(mouse, x + _placeOffsetX, y + _placeOffsetY);
                break;
            case Gesture.Turn when !_moved:
                // A tap: a click where it was (a pocket, when one's to be called).
                area.HandleMouseDown(mouse, (int)_downX, (int)_downY);
                area.HandleMouseUp(mouse, (int)_downX, (int)_downY);
                break;
            case Gesture.Pull:
                Release();
                break;
        }
    }

    /// <summary>A finger went down on the power bar at height <paramref name="y"/>.</summary>
    public bool PowerBarDown(int y)
    {
        if (!CanAim)
        {
            return false;
        }

        Cue.RequestFocus(true);
        handler.PullHintPending = false;
        _gesture = Gesture.PowerBar;
        _downY = y;

        if (Cue.IsPulled)
        {
            // Carry on from the pull already there.
            _downY -= Cue.PullDistance * PowerBarTravel / Cue.MaxPower;
        }

        Cue.SetPulled(true);

        return true;
    }

    /// <summary>The finger on the power bar moved: further down pulls the cue further back.</summary>
    public void PowerBarDrag(int y)
    {
        if (_gesture != Gesture.PowerBar || !Cue.IsPulled)
        {
            return;
        }

        var pull = Math.Clamp((y - _downY) * Cue.MaxPower / PowerBarTravel, 0, Cue.MaxPower);
        Cue.PullCue(pull);
        area.PoolAimer.RequestUpdate();
    }

    public void PowerBarUp()
    {
        if (_gesture == Gesture.PowerBar)
        {
            _gesture = Gesture.None;
            Release();
        }
    }

    /// <summary>Lets go of a pulled cue: shoots, or (barely pulled) takes the shot back.</summary>
    private void Release()
    {
        if (!Cue.IsPulled)
        {
            return;
        }

        if (Cue.PullDistance >= MinimumPull && CanAim)
        {
            Cue.Strike();
        }
        else
        {
            Cue.DoResetCue();
        }

        area.PoolAimer.RequestUpdate();
    }

    /// <summary>The drag on the cue went far enough: along the cue it pulls it back, across it turns it.</summary>
    private void Decide(int x, int y)
    {
        var cue = Cue.Cue;
        var length = cue.Abs();
        var alongX = length > 0 ? cue.X / length : 0;
        var alongY = length > 0 ? cue.Y / length : 0;
        var moveX = x - _downX;
        var moveY = y - _downY;
        var along = moveX * alongX + moveY * alongY;
        var across = moveX * alongY - moveY * alongX;

        if (Math.Abs(along) >= Math.Abs(across))
        {
            _gesture = Gesture.Pull;
            handler.PullHintPending = false;
            Cue.BeginPullAt(_downX, _downY);
        }
        else
        {
            _gesture = Gesture.Turn;
            StartTurning(_downX, _downY);
        }
    }

    private void StartTurning(float x, float y)
    {
        if (Cue.IsPulled)
        {
            Cue.DoResetCue();
        }

        var ball = Cue.SelectedBall!;
        _fingerAngle = Math.Atan2(y - ball.FloatY, x - ball.FloatX);
        _cueAngle = Math.Atan2(Cue.Cue.Y, Cue.Cue.X);
    }

    /// <summary>Turns the cue by the angle the finger swept round the ball since it last moved.</summary>
    private void Turn(int x, int y)
    {
        if (Cue.SelectedBall is not { } ball || Distance(x, y, ball.FloatX, ball.FloatY) < SteadyDistance)
        {
            return;
        }

        var angle = Math.Atan2(y - ball.FloatY, x - ball.FloatX);
        var swept = angle - _fingerAngle;

        // The short way round (across the angle's wrap from π to -π).
        if (swept > Math.PI)
        {
            swept -= 2 * Math.PI;
        }
        else if (swept < -Math.PI)
        {
            swept += 2 * Math.PI;
        }

        _fingerAngle = angle;

        if (swept == 0)
        {
            return;
        }

        _cueAngle += swept;
        Cue.AimAt((float)(ball.FloatX + Math.Cos(_cueAngle) * AimRadius), (float)(ball.FloatY + Math.Sin(_cueAngle) * AimRadius), false);
        area.PoolAimer.RequestUpdate();
    }

    /// <summary>(x, y) is within reach of the cue: of the line from its tip to its butt.</summary>
    private bool IsOnCue(float x, float y)
    {
        var tipX = Cue.Tip.X;
        var tipY = Cue.Tip.Y;
        var cueX = Cue.Cue.X;
        var cueY = Cue.Cue.Y;
        var lengthSquared = cueX * cueX + cueY * cueY;

        if (lengthSquared <= 0)
        {
            return false;
        }

        var along = Math.Clamp(((x - tipX) * cueX + (y - tipY) * cueY) / lengthSquared, 0, 1);

        return Distance(x, y, tipX + cueX * along, tipY + cueY * along) <= CueReach;
    }

    private static float Distance(float x1, float y1, float x2, float y2) => MathF.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
}
