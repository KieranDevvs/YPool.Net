using System;
using YPool.Common.Numerics;
namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.Vel</c>: a <see cref="YIVector"/> plus a scalar side spin ("english").
/// <see cref="Add(int)"/> is overridden to change the spin, as in Java.
/// </summary>
public sealed class Vel : YIVector
{
    private int _spin;

    public Vel() => SetSpin(0);

    public Vel(int x, int y, int spin)
    {
        Set(x, y);
        SetSpin(spin);
    }

    public override void Add(int amount) => SetSpin(_spin + amount);

    /// <summary>Java <c>he</c>: magnitude of the spin.</summary>
    public int AbsSpin => WrappingMath.Abs(_spin);

    public override YIVector Copy() => new Vel(X, Y, _spin);

    /// <summary>Java <c>ke</c>.</summary>
    public int Spin => _spin;

    /// <summary>Java <c>ne</c>: reduce the spin magnitude by |amount|, clamping at zero, keeping its sign.</summary>
    public void ReduceSpin(int amount)
    {
        var sign = _spin < 0 ? -1 : 1;
        var remaining = AbsSpin - WrappingMath.Abs(amount);
        remaining = remaining < 0 ? 0 : sign * remaining;
        SetSpin(remaining);
    }

    /// <summary>Java <c>setVel</c>.</summary>
    public Vel SetSpin(int spin)
    {
        _spin = spin;
        return this;
    }

    public override string ToString() => FormattableString.Invariant($"vel=({PoolMath.FixedToFloat(X)},{PoolMath.FixedToFloat(Y)})");
}
