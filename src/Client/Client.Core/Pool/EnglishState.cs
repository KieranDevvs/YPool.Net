using YPool.Common.Numerics;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Room;

/// <summary>Where on the cue ball the shooter is aiming (message <c>0x81</c>), 16.16.</summary>
public sealed class EnglishState : IWireSerializable
{
    public int X { get; set; }
    public int Y { get; set; }

    public static EnglishState FromFloats(float x, float y) => new() { X = Fixed.FromFloat(x).Raw, Y = Fixed.FromFloat(y).Raw };

    public void Read(IWireReader input)
    {
        input.ReadInt();
        X = input.ReadInt();
        Y = input.ReadInt();
    }

    public void Write(IWireWriter output)
    {
        output.WriteInt(8);
        output.WriteInt(X);
        output.WriteInt(Y);
    }

    public EnglishState Clone() => (EnglishState)MemberwiseClone();
}
