using YPool.Common.Numerics;
using System.Collections.Generic;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>
/// Java <c>y.po.PoolAreaHandler</c>: what the table drawing (<see cref="PoolArea"/>, <see cref="PoolAimer"/>,
/// <see cref="CueSprite"/>, <see cref="Aim"/>, <see cref="PowerBar"/>) needs from the table window (Java
/// <c>YahooPoolTable</c>, which implemented it). Members keep the Java order; renamed ones give the Java name.
/// </summary>
public interface IPoolAreaHandler
{
    /// <summary>Java <c>cueActive</c>: the cue is shown, on a ball and active (Java: <c>cueSprite.wk()</c>).</summary>
    bool CueActive();

    /// <summary>Java <c>Fd</c>: shows a hint in the table's message line for my seat (Java: <c>Lq(getMySitIndex(), s)</c>).</summary>
    void ShowMessage(string message);

    /// <summary>Java <c>get_n</c>: the "how to pull the cue" hint hasn't been replaced yet.</summary>
    bool GetPullHintPending();

    /// <summary>Java <c>getBallInPlayArea</c> (a <c>Vector&lt;IBall&gt;</c>): the balls on the table.</summary>
    List<PoolBall> GetBallInPlayArea();

    /// <summary>Java <c>getBounceArea</c>: property <c>OUT_OF_BOUNCE_AREA</c>.</summary>
    YRectangle? GetBounceArea();

    /// <summary>Java <c>getCenterPoint</c>: property <c>CENTER_POINT</c>.</summary>
    YIPoint? GetCenterPoint();

    /// <summary>Java <c>getInArea</c>: property <c>IN_AREA</c>.</summary>
    FixedRectangle? GetInArea();

    Fixed GetLinearFriction();

    int GetMySitIndex();

    /// <summary>Java <c>getObstacles</c>: property <c>OBSTACLES</c>.</summary>
    Obstacle[]? GetObstacles();

    /// <summary>Java <c>getPlayArea</c>: property <c>PLAY_AREA_BALLS</c>.</summary>
    FixedRectangle? GetPlayArea();

    /// <summary>Java <c>getPocketArea</c>: property <c>OUT_OF_POCKET_AREA</c>.</summary>
    YRectangle? GetPocketArea();

    /// <summary>Java <c>getPool</c> (a <c>common.po.Pool</c>).</summary>
    PoolGame GetPool();

    /// <summary>Java <c>getProperty</c>: the game's property (Java <c>pool.getProperty</c>).</summary>
    object? GetProperty(string name);

    Fixed GetRotationFriction();

    Fixed GetSideRotationFriction();

    /// <summary>Java <c>getSitCount</c>: 1 at a training table, else 2.</summary>
    int GetSitCount();

    /// <summary>Java <c>getSlots</c> (<c>Slot[]</c>): property <c>SLOTS</c>.</summary>
    Pocket[]? GetSlots();

    /// <summary>Java <c>handleColl</c>: counts a collision for the sounds (4: a ball was pocketed).</summary>
    void HandleCollision(int kind);

    /// <summary>Java <c>haveInitTimePorMove</c>: the table has a shot clock.</summary>
    bool HaveInitialTimePerMove();

    /// <summary>Java <c>Hd</c>: shows the hint for my turn (place the ball, call the pocket, aim...).</summary>
    void ShowTurnHint();

    bool IsMyTurn();

    /// <summary>Java <c>isSmallWidows</c>: the small table layout (english outside the table area).</summary>
    bool IsSmallWindows();

    string LookupString(int id);

    /// <summary>Java <c>reset</c>: the training table's Reset button (Java sends <c>'ﾃ'</c>).</summary>
    void Reset();

    /// <summary>Java <c>set_n</c>.</summary>
    void SetPullHintPending(bool value);

    /// <summary>Java <c>setSlot</c>: I clicked pocket <paramref name="slot"/> (calls it, if it's my shot and a call is due).</summary>
    void SetSlot(int slot);

    /// <summary>Java <c>strike</c>: the cue was released: shoot.</summary>
    void Strike();

    /// <summary>
    /// Java <c>Sz</c>: the seat panel of <paramref name="seat"/> (a <c>y.ycontrols.SitContainer</c> in Java; the C#
    /// port of that class belongs to the table window, so any component will do here).
    /// </summary>
    YahooComponent GetSitContainer(int seat);

    /// <summary>Java <c>updatePB</c>: I placed ball <paramref name="index"/> at (x, y) (16.16), ball in hand.</summary>
    void UpdatePlacedBall(int index, Fixed x, Fixed y);
}
