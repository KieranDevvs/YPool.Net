using System.Globalization;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>Where one ball ended a shot.</summary>
public readonly record struct BallPosition(int Index, Fixed X, Fixed Y, int Slot)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Index}:({X.ToFloat():0.###},{Y.ToFloat():0.###}){(Slot >= 0 ? $" pocket {Slot}" : "")}");
}
