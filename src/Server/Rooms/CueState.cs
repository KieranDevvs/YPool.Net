using System;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Server.Rooms;

/// <summary>The shooter's cue (tip, tip offset, power 0–120) relayed to watchers.</summary>
public sealed class CueState
{
    public YIPoint Tip { get; } = new();
    public YIPoint TipOffset { get; } = new();
    public int Power { get; private set; }

    public void Set(int tipX, int tipY, int offsetX, int offsetY, int power)
    {
        Tip.SetCoordinates(Fixed.FromRaw(tipX), Fixed.FromRaw(tipY));
        TipOffset.SetCoordinates(Fixed.FromRaw(offsetX), Fixed.FromRaw(offsetY));
        Power = Math.Clamp(power, 0, 120);
    }

    /// <summary>Tip x, y, offset x, y, power.</summary>
    public void Write(ServerMessage message) =>
        message.Int(Tip.X.Raw).Int(Tip.Y.Raw).Int(TipOffset.X.Raw).Int(TipOffset.Y.Raw).Int(Power);
}
