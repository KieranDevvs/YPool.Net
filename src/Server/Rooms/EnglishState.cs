using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>Where the shooter is hitting the cue ball (spin).</summary>
public sealed class EnglishState : IWireSerializable
{
    public YIPoint Position { get; } = new();

    public void Read(IWireReader input)
    {
        input.ReadInt();
        Position.Read(input);
    }

    public void Write(IWireWriter output)
    {
        output.WriteInt(8);
        Position.Write(output);
    }
}
