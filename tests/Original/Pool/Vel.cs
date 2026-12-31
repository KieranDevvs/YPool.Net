using System;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>
/// A <see cref="YIVector"/> plus a scalar side spin ("english"). <see cref="Add(Fixed)"/> is overridden to change
/// the spin instead of the length.
/// </summary>
[SnapshotState(Kind = 1)]
public sealed partial class Vel : YIVector
{
    private Fixed _spin;

    public Vel() => SetSpin(Fixed.Zero);

    public Vel(Fixed x, Fixed y, Fixed spin)
    {
        Set(x, y);
        SetSpin(spin);
    }

    public override void Add(Fixed amount) => SetSpin(_spin + amount);

    /// <summary>The magnitude of the spin.</summary>
    public Fixed AbsSpin => _spin.Abs();

    public override YIVector Copy() => new Vel(X, Y, _spin);

    public Fixed Spin => _spin;

    /// <summary>Reduces the spin's magnitude by |<paramref name="amount"/>|, clamping at zero, keeping its sign.</summary>
    public void ReduceSpin(Fixed amount)
    {
        var sign = _spin < Fixed.Zero ? -1 : 1;
        var remaining = AbsSpin - amount.Abs();
        remaining = remaining < Fixed.Zero ? Fixed.Zero : remaining * sign;
        SetSpin(remaining);
    }

    public Vel SetSpin(Fixed spin)
    {
        _spin = spin;
        return this;
    }

    public override string ToString() => FormattableString.Invariant($"vel=({X.ToFloat()},{Y.ToFloat()})");
}
