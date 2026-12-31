using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>
/// Tells the <see cref="PlayerControls"/> what the mouse, the fingers and the keys do at the table, and what is under them. The mouse has
/// the original's controls: its left button aims, and its right button, or the left with shift, pulls the cue back. A finger has no
/// buttons to tell those apart, so it turns the cue from anywhere on the cloth and pulls it by the cue itself, or by the power bar.
/// </summary>
public sealed class TableHands(PoolArea area, PlayerControls controls)
{
    /// <summary>A finger this close to a ball's middle is on it, in pixels squared: it is wider than a ball, which the mouse has to be inside.</summary>
    private const int FingerReach = 16 * 16;
    private const int MouseReach = 10 * 10 - 1;

    /// <summary>A finger this close to the cue is on it, in pixels.</summary>
    private const int CueReach = 14;

    /// <summary>The middle of the spin ball, in the control it is on.</summary>
    private const int SpinBallX = 25;
    private const int SpinBallY = 43;

    /// <summary>The mouse or a finger on the table or the cue.</summary>
    /// <param name="mouse">What it does.</param>
    /// <param name="x">Where it is, in pixels from the table's corner.</param>
    /// <param name="y">The same, downwards.</param>
    /// <param name="hitsCue">The pointer is on the cue.</param>
    public bool OnTable(MouseEvent mouse, int x, int y, bool hitsCue) =>
        mouse.Kind == MouseEventKind.Down ? PressTable(mouse, x, y, hitsCue) : Do(mouse, x, y);

    public bool OnSpinBall(MouseEvent mouse) => PressOrDo(mouse, Spot.SpinBall, mouse.X - SpinBallX, mouse.Y - SpinBallY);

    public bool OnPowerBar(MouseEvent mouse) => PressOrDo(mouse, Spot.PowerBar, mouse.X, mouse.Y);

    /// <summary>
    /// A finger on a phone's own power bar or spin ball, which are larger than these. It does here what it would do on them.
    /// </summary>
    /// <param name="on">The power bar or the spin ball.</param>
    /// <param name="kind">It goes down, moves, comes up or is taken away.</param>
    /// <param name="hand">Which finger.</param>
    /// <param name="x">On the spin ball: where the mark is to be, in half pixels from the centre.</param>
    /// <param name="y">The same, downwards. On the power bar: how far down it the finger is, in its pixels.</param>
    public void OnPhone(Spot on, InputKind kind, int hand, int x, int y)
    {
        var input = default(Input) with { Kind = kind, Hand = hand, With = HandKind.Finger, On = on, X = x, Y = y, Ball = Controls.NoBall, Pocket = Pockets.None };

        if (on != Spot.SpinBall || kind is not (InputKind.Press or InputKind.Drag))
        {
            Send(input);

            return;
        }

        // A finger takes the mark along from where it was. This one is to have it where it is.
        if (kind == InputKind.Press)
        {
            Send(input with { X = 0, Y = 0 });
        }

        var hold = controls.State.OnMark;

        if (hold.Grip != Grip.None && hold.Hand == hand)
        {
            Send(input with { Kind = InputKind.Drag, X = x - hold.Was.X, Y = y - hold.Was.Y });
        }
    }

    private void Send(Input input)
    {
        if (input.Kind == InputKind.Press)
        {
            Press(input);
        }
        else if (area.Ready)
        {
            controls.Do(input);
        }
    }

    /// <summary>A key goes down, or repeats, or comes up. While the cue is ours the keys are for it, those it has no use for too.</summary>
    public bool OnKey(KeyEvent typed)
    {
        var isForUs = controls.IsAiming || !typed.IsPress;

        if (area.Ready && KeyOf(typed.Key) is { } key)
        {
            controls.Do(default(Input) with
            {
                Kind = typed.IsPress ? InputKind.KeyDown : InputKind.KeyUp,
                Key = key,
                Fast = typed.Modifiers.HasFlag(ModifierKeys.Shift),
            });
        }

        return isForUs;
    }

    /// <summary>The keyboard has gone to something else: whatever keys were down, we won't hear of them coming up.</summary>
    public void LoseKeys()
    {
        if (area.Ready)
        {
            controls.Do(InputKind.LoseKeys);
        }
    }

    private static ControlKey? KeyOf(KeyCode key) => key switch
    {
        KeyCode.Left => ControlKey.Left,
        KeyCode.Right => ControlKey.Right,
        KeyCode.Up => ControlKey.Up,
        KeyCode.Down => ControlKey.Down,
        KeyCode.Space => ControlKey.Shoot,
        KeyCode.Escape => ControlKey.Back,
        _ => null,
    };

    private bool PressTable(MouseEvent mouse, int x, int y, bool hitsCue)
    {
        var isOnCue = mouse.IsTouch ? area.CueSprite.IsNear(x, y, CueReach) : hitsCue;
        var ball = mouse.IsTouch ? BallUnderFinger(x, y) : BallAt(x, y, MouseReach);
        var sprite = ball == Controls.NoBall ? null : area.BallSprites[ball];

        return Press(default(Input) with
        {
            Hand = mouse.Hand,
            With = mouse.IsTouch ? HandKind.Finger
                : mouse.Modifiers == ModifierKeys.Meta || (isOnCue && mouse.Modifiers == ModifierKeys.Shift) ? HandKind.Right
                : HandKind.Left,
            On = isOnCue ? Spot.Cue : Spot.Table,
            X = x,
            Y = y,
            Ball = ball,
            BallX = sprite?.CentreX ?? 0,
            BallY = sprite?.CentreY ?? 0,
            Pocket = PocketAt(x, y),
        });
    }

    private bool PressOrDo(MouseEvent mouse, Spot on, int x, int y) => mouse.Kind != MouseEventKind.Down ? Do(mouse, x, y) : Press(default(Input) with
    {
        Hand = mouse.Hand,
        With = mouse.IsTouch ? HandKind.Finger : HandKind.Left,
        Again = mouse.IsTouch && mouse.ClickCount >= 2,
        On = on,
        X = x,
        Y = y,
        Ball = Controls.NoBall,
        Pocket = Pockets.None,
    });

    private bool Press(Input input)
    {
        // The keys are for the cue again, wherever on the table the press is.
        area.CueSprite.RequestFocus(true);

        if (area.Ready)
        {
            controls.Do(input with { Kind = InputKind.Press });
        }

        return true;
    }

    /// <summary>A hand that is down moves, comes up or is taken away.</summary>
    private bool Do(MouseEvent mouse, int x, int y)
    {
        InputKind? kind = mouse.Kind switch
        {
            MouseEventKind.Drag => InputKind.Drag,
            MouseEventKind.Up => InputKind.Release,
            MouseEventKind.TakenAway => InputKind.TakeAway,
            _ => null,
        };

        if (kind is { } what && area.Ready)
        {
            controls.Do(default(Input) with { Kind = what, Hand = mouse.Hand, X = x, Y = y });
        }

        return true;
    }

    /// <summary>The cue's own ball if the finger is on that, whatever other ball is nearer: it is the one to be moved.</summary>
    private int BallUnderFinger(int x, int y)
    {
        var own = controls.State.Ball;

        return own != Controls.NoBall && area.BallSprites[own].DistanceSquared(x, y) <= FingerReach ? own : BallAt(x, y, FingerReach);
    }

    /// <summary>The nearest ball to (x, y) within <paramref name="reach"/>, squared: one on the table if there is one.</summary>
    private int BallAt(int x, int y, int reach)
    {
        var found = Controls.NoBall;

        foreach (var sprite in area.BallSprites)
        {
            if (sprite.Active && sprite.DistanceSquared(x, y) <= reach && (found == Controls.NoBall || IsBetter(sprite, area.BallSprites[found], x, y)))
            {
                found = sprite.Index;
            }
        }

        return found;
    }

    private static bool IsBetter(BallSprite sprite, BallSprite other, int x, int y) =>
        sprite.GetInSlot() == other.GetInSlot() ? sprite.DistanceSquared(x, y) < other.DistanceSquared(x, y) : other.GetInSlot();

    private static int PocketAt(int x, int y)
    {
        for (var pocket = 0; pocket < Pockets.Count; pocket++)
        {
            if (Pockets.Takes(pocket, new Vec(x << 16, y << 16)))
            {
                return pocket;
            }
        }

        return Pockets.None;
    }
}
