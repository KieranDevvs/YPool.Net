using System.Collections.Generic;
using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// What the table drawing (<see cref="PoolArea"/>, <see cref="PoolAimer"/>,
/// <see cref="CueSprite"/>, <see cref="Aim"/>, <see cref="PowerBar"/>) needs from the table window, which implements
/// it.
/// </summary>
public interface IPoolAreaHandler
{
    /// <summary>The cue is shown, on a ball and active (<see cref="CueSprite.IsAiming"/>).</summary>
    bool CueActive();

    /// <summary>Shows a hint in the table's message line for my seat.</summary>
    void ShowMessage(string message);

    /// <summary>The "how to pull the cue" hint hasn't been replaced yet.</summary>
    bool PullHintPending
    {
        get;
        set;
    }

    /// <summary>The balls on the table.</summary>
    List<PoolBall> GetBallInPlayArea();

    /// <summary>The table's bounce-free zone (pixels): inside it no cushion can be reached this tick.</summary>
    YRectangle? BounceArea { get; }

    /// <summary>The centre of the table (16.16).</summary>
    YIPoint? CenterPoint { get; }

    /// <summary>The play area shrunk by 9 pixels on each side (16.16).</summary>
    FixedRectangle? InArea { get; }

    Fixed LinearFriction { get; }

    int MySitIndex { get; }

    /// <summary>The cushion segments.</summary>
    Obstacle[]? Obstacles { get; }

    /// <summary>Where ball centres may be (16.16).</summary>
    FixedRectangle? PlayArea { get; }

    /// <summary>The pocket-free zone (pixels): inside it no pocket can be reached.</summary>
    YRectangle? PocketArea { get; }

    /// <summary>The game being played.</summary>
    PoolGame GetPool();


    Fixed RotationFriction { get; }

    Fixed SideRotationFriction { get; }

    /// <summary>1 at a training table, else 2.</summary>
    int SitCount { get; }

    /// <summary>The six pockets.</summary>
    Pocket[]? Slots { get; }

    /// <summary>Counts a collision for the sounds (4: a ball was pocketed).</summary>
    void HandleCollision(CollisionKind kind);

    /// <summary>The table has a shot clock.</summary>
    bool HaveInitialTimePerMove();

    /// <summary>Shows the hint for my turn (place the ball, call the pocket, aim...).</summary>
    void ShowTurnHint();

    bool IsMyTurn();

    /// <summary>The small table layout (english outside the table area).</summary>
    bool IsSmallWindows();

    string LookupString(TextId id);

    /// <summary>The training table's Reset button (sends <c>'ﾃ'</c>).</summary>
    void Reset();

    /// <summary>I clicked pocket <paramref name="slot"/> (calls it, if it's my shot and a call is due).</summary>
    void SetSlot(int slot);

    /// <summary>The cue was released: shoot.</summary>
    void Strike();

    /// <summary>
    /// The seat panel of <paramref name="seat"/> (at a table window, its <c>SitContainer</c>; the pool
    /// area only needs a component).
    /// </summary>
    YahooComponent GetSitContainer(int seat);

    /// <summary>I placed ball <paramref name="index"/> at (x, y) (16.16), ball in hand.</summary>
    void UpdatePlacedBall(int index, Fixed x, Fixed y);
}
