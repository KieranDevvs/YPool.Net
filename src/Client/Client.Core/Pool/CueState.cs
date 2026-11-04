using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>
/// The shooter's cue as relayed to watchers (Java <c>CueSprite.read/write</c>, message <c>0x80</c>): where the
/// cue tip is, the cue's direction/length vector, and the power (0–120). Coordinates are 16.16 table pixels.
/// </summary>
public sealed class CueState : IWireSerializable
{
    public int TipX { get; set; }
    public int TipY { get; set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public int Power { get; set; }

    public static CueState FromFloats(float tipX, float tipY, float offsetX, float offsetY, int power) => new()
    {
        TipX = PoolMath.FloatToFixed(tipX),
        TipY = PoolMath.FloatToFixed(tipY),
        OffsetX = PoolMath.FloatToFixed(offsetX),
        OffsetY = PoolMath.FloatToFixed(offsetY),
        Power = power,
    };

    public void Read(WireReader input)
    {
        input.ReadInt();
        TipX = input.ReadInt();
        TipY = input.ReadInt();
        OffsetX = input.ReadInt();
        OffsetY = input.ReadInt();
        Power = input.ReadInt();
    }

    public void Write(WireWriter output)
    {
        output.WriteInt(20);
        output.WriteInt(TipX);
        output.WriteInt(TipY);
        output.WriteInt(OffsetX);
        output.WriteInt(OffsetY);
        output.WriteInt(Power > 120 ? 120 : Power);
    }

    public CueState Clone() => (CueState)MemberwiseClone();
}
