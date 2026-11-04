using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>Java <c>server.po.English</c>: where the shooter is hitting the cue ball (spin).</summary>
public sealed class EnglishState : IWireSerializable
{
    public YIPoint Position { get; } = new();

    public void Read(WireReader input)
    {
        input.ReadInt();
        Position.Read(input);
    }

    public void Write(WireWriter output)
    {
        output.WriteInt(8);
        Position.Write(output);
    }
}
