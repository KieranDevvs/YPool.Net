using YPool.Common.Numerics;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>
/// The shooter's cue as relayed to watchers: where the cue tip is, the cue's direction/length vector, and the power
/// (0–120). Coordinates are 16.16 table pixels.
/// </summary>
public sealed class CueState
{
    public int TipX { get; set; }
    public int TipY { get; set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public int Power { get; set; }

    public static CueState FromFloats(float tipX, float tipY, float offsetX, float offsetY, int power) => new()
    {
        TipX = Fixed.FromFloat(tipX).Raw,
        TipY = Fixed.FromFloat(tipY).Raw,
        OffsetX = Fixed.FromFloat(offsetX).Raw,
        OffsetY = Fixed.FromFloat(offsetY).Raw,
        Power = power,
    };

    /// <summary>The fields of a <see cref="ServerMessageId.Cue"/> after its seat.</summary>
    internal void Read(WireReader input)
    {
        TipX = input.ReadInt();
        TipY = input.ReadInt();
        OffsetX = input.ReadInt();
        OffsetY = input.ReadInt();
        Power = input.ReadInt();
    }

    /// <summary>This cue as the shooter sends it (the power at most 120, as the original sent it).</summary>
    internal ClientMessage.Cue ToMessage(int table) => new(table, TipX, TipY, OffsetX, OffsetY, Power > 120 ? 120 : Power);

    public CueState Clone() => (CueState)MemberwiseClone();
}
