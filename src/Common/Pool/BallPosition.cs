using System.Globalization;

namespace YPool.Common.Pool;

/// <summary>Where one ball ended a shot.</summary>
public readonly record struct BallPosition(int Index, int X, int Y, int Slot)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Index}:({PoolMath.FixedToFloat(X):0.###},{PoolMath.FixedToFloat(Y):0.###}){(Slot >= 0 ? $" pocket {Slot}" : "")}");
}
