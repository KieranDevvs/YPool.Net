using YPool.Common.Numerics;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>Where on the cue ball the shooter is aiming, 16.16.</summary>
public sealed class EnglishState
{
    public int X { get; set; }
    public int Y { get; set; }

    public static EnglishState FromFloats(float x, float y) => new() { X = Fixed.FromFloat(x).Raw, Y = Fixed.FromFloat(y).Raw };

    /// <summary>The fields of a <see cref="ServerMessageId.English"/> after its seat.</summary>
    internal void Read(WireReader input)
    {
        X = input.ReadInt();
        Y = input.ReadInt();
    }

    internal ClientMessage.English ToMessage(int table) => new(table, X, Y);

    public EnglishState Clone() => (EnglishState)MemberwiseClone();
}
