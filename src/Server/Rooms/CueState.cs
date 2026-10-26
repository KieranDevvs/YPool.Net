using System;
using YPool.Common.Java;
using YPool.Common.Pool;

namespace YPool.Server.Rooms;

/// <summary>Java <c>server.po.Cue</c>: the shooter's cue (tip, tip offset, power 0–120) relayed to watchers.</summary>
public sealed class CueState : IJavaSerializable
{
    public YIPoint Tip { get; } = new();
    public YIPoint TipOffset { get; } = new();
    public int Power { get; private set; }

    public void Read(JavaDataReader input)
    {
        input.ReadInt();
        Tip.Read(input);
        TipOffset.Read(input);
        Power = Math.Clamp(input.ReadInt(), 0, 120);
    }

    public void Write(JavaDataWriter output)
    {
        output.WriteInt(20);
        Tip.Write(output);
        TipOffset.Write(output);
        output.WriteInt(Math.Clamp(Power, 0, 120));
    }
}
