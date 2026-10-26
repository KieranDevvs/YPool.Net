using YPool.Common.Java;
using YPool.Common.Pool;

namespace YPool.Client.Core.Room;

/// <summary>Where on the cue ball the shooter is aiming (Java <c>English</c>, message <c>0x81</c>), 16.16.</summary>
public sealed class EnglishState : IJavaSerializable
{
    public int X { get; set; }
    public int Y { get; set; }

    public static EnglishState FromFloats(float x, float y) => new() { X = PoolMath.FloatToFixed(x), Y = PoolMath.FloatToFixed(y) };

    public void Read(JavaDataReader input)
    {
        input.ReadInt();
        X = input.ReadInt();
        Y = input.ReadInt();
    }

    public void Write(JavaDataWriter output)
    {
        output.WriteInt(8);
        output.WriteInt(X);
        output.WriteInt(Y);
    }

    public EnglishState Clone() => (EnglishState)MemberwiseClone();
}
