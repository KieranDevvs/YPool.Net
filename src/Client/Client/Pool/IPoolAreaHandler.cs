using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>What the table drawing (<see cref="PoolArea"/> and what is on it) needs from the table window, which implements it.</summary>
public interface IPoolAreaHandler
{
    /// <summary>The game being played.</summary>
    ShownGame GetPool();

    /// <summary>There are balls to show: a game has begun here, now or before.</summary>
    bool ShowsBalls { get; }

    /// <summary>What our controls go by of the game.</summary>
    Lineup Lineup { get; }

    /// <summary>The shooter's cue and spin mark, as their screen last told.</summary>
    CueView WatchedCue { get; }

    bool IsMyTurn();

    /// <summary>1 at a training table, else 2.</summary>
    int SitCount { get; }

    /// <summary>The table has a shot clock.</summary>
    bool HaveInitialTimePerMove();

    /// <summary>The small table layout (english outside the table area).</summary>
    bool IsSmallWindows();

    string LookupString(TextId id);

    /// <summary>
    /// The seat panel of <paramref name="seat"/> (at a table window, its <c>SitContainer</c>; the pool
    /// area only needs a component).
    /// </summary>
    YahooComponent GetSitContainer(int seat);

    /// <summary>What questions open over, which the drawing is somewhere on: the cue lies on it too, under them.</summary>
    YahooControl Front { get; }

    /// <summary>Counts a collision for the sounds.</summary>
    void HandleCollision(CollisionKind kind);

    /// <summary>Shows a hint in the table's message line for my seat.</summary>
    void ShowMessage(string message);

    /// <summary>The "how to pull the cue" hint hasn't been replaced yet.</summary>
    bool PullHintPending { get; set; }

    /// <summary>Shows the hint for my turn (place the ball, call the pocket, aim...).</summary>
    void ShowTurnHint();

    /// <summary>The training table's Reset button.</summary>
    void Reset();

    /// <summary>Takes our shot.</summary>
    /// <param name="ball">The ball struck.</param>
    /// <param name="tip">Where the cue's tip was pulled back to, from the ball's centre (16.16).</param>
    /// <param name="spin">Where on the ball it strikes, from the middle (16.16).</param>
    /// <returns>Whether it was sent.</returns>
    bool Strike(int ball, Vec tip, Vec spin);

    /// <summary>Puts a ball at <paramref name="place"/> (16.16). Gives whether the server was asked.</summary>
    bool PlaceBall(int ball, Vec place);

    void CallPocket(int pocket);

    /// <summary>Our cue and spin mark have moved: the others at the table are to see them.</summary>
    void TellCue(CueView cue);
}
