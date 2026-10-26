using YPool.Common.Java;
using YPool.Common.Pool;

namespace YPool.Server.Rooms;

/// <summary>Java <c>server.po.English</c>: where the shooter is hitting the cue ball (spin).</summary>
public sealed class EnglishState : IJavaSerializable
{
    public YIPoint Position { get; } = new();

    public void Read(JavaDataReader input)
    {
        input.ReadInt();
        Position.Read(input);
    }

    public void Write(JavaDataWriter output)
    {
        output.WriteInt(8);
        Position.Write(output);
    }
}
