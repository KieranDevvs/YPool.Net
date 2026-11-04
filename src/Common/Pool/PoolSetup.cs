using YPool.Common.Numerics;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>Port of <c>common.po.PoolSetup</c>: defaults shared by the setups.</summary>
[SnapshotState]
public abstract partial class PoolSetup : ISetup
{
    [SnapshotIgnore]
    protected readonly PoolGame Pool;

    /// <summary>Java <c>b</c>.</summary>
    protected bool WinFlag;

    protected bool TurnChanged;

    protected PoolSetup(PoolGame pool) => Pool = pool;

    public virtual bool IsNineBall => false;

    public object? Get(string name) => Pool.Context.Geometry.Get(name);

    public virtual FixedRectangle GetAimBallInitialArea() => new(Fixed.Zero, Fixed.Zero, Fixed.Zero, Fixed.Zero);

    public virtual int GetBallCount() => 8;

    public virtual YIPoint GetInitialPosition(int index) => new();

    public virtual int GetSlotIndex() => -1;

    public virtual int GetState() => 0;

    public virtual PoolBall? GetWhiteBall() => null;

    public virtual void InitializeWB()
    {
    }

    public virtual bool IsFoul() => false;

    public bool IsTurnChanged() => TurnChanged;

    public abstract bool IsWhiteBall(PoolBall ball);

    public virtual bool RestrictsBreakPlacement() => false;

    public abstract bool CanPlaceBall(PoolBall ball);

    public virtual void Read(WireReader input)
    {
    }

    public virtual void OnStrike()
    {
    }

    public virtual int GetTargetBall() => -1;

    public virtual bool WhiteBallPocketed() => false;

    public virtual void Write(WireWriter output)
    {
    }

    public bool GetWinFlag() => WinFlag;

    protected static YIPoint PixelPoint(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    /// <summary>The common 16-ball rack used by 8-ball and training.</summary>
    protected static YIPoint[] SixteenBallRack() =>
    [
        PixelPoint(154, 148), PixelPoint(393, 149), PixelPoint(412, 160), PixelPoint(412, 138), PixelPoint(431, 126), PixelPoint(431, 172), PixelPoint(431, 149), PixelPoint(450, 137),
        PixelPoint(450, 161), PixelPoint(450, 115), PixelPoint(450, 183), PixelPoint(469, 126), PixelPoint(469, 172), PixelPoint(469, 103), PixelPoint(469, 195), PixelPoint(469, 149),
    ];
}
