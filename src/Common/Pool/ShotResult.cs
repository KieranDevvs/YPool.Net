using System;
using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.PoolData</c>: the outcome of a shot, sent between client and server
/// (first ball hit, cushion contact, pocketed balls, and every ball's final position and pocket).
/// </summary>
public sealed class ShotResult : IWireSerializable
{
    public bool TurnCollided;

    /// <summary>Java <c>c</c>: a cushion was hit.</summary>
    public bool SideCollided;

    public int FirstCollidedBall = -1;
    public IntBuffer TurnPocketed = new();

    /// <summary>Groups of four ints per ball: index, x, y, pocket.</summary>
    public IntBuffer TurnInArea = new();

    public bool Cleared = true;

    public string ClientTs()
    {
        var builder = new System.Text.StringBuilder(FormattableString.Invariant(
            $" turnCollided={TurnCollided} firstCollidedBall={FirstCollidedBall} turnPocketed={TurnPocketed}\n"));

        for (var i = 0; i < TurnInArea.Count;)
        {
            var index = TurnInArea[i++];
            var x = TurnInArea[i++];
            var y = TurnInArea[i++];
            var slot = TurnInArea[i++];
            builder.Append(FormattableString.Invariant($"[{index} {Fixed.FromRaw(x).ToFloat()} {Fixed.FromRaw(y).ToFloat()} {slot}], "));
        }

        return builder.ToString();
    }

    /// <summary>Java <c>Kw</c>: copy this result into <paramref name="target"/>.</summary>
    public void CopyTo(ShotResult target)
    {
        target.TurnCollided = TurnCollided;
        target.SideCollided = SideCollided;
        target.FirstCollidedBall = FirstCollidedBall;
        target.TurnPocketed.Clear();
        target.TurnInArea.Clear();

        for (var i = 0; i < TurnPocketed.Count; i++)
        {
            target.TurnPocketed.Add(TurnPocketed[i]);
        }

        for (var j = 0; j < TurnInArea.Count; j++)
        {
            target.TurnInArea.Add(TurnInArea[j]);
        }

        target.Cleared = false;
    }

    /// <summary>Java <c>read(DataInput)</c>. Note it appends to the buffers without clearing, as in Java.</summary>
    public void Read(WireReader input)
    {
        TurnCollided = input.ReadBoolean();
        SideCollided = input.ReadBoolean();
        FirstCollidedBall = input.ReadInt();
        var pocketed = input.ReadInt();

        for (var j = 0; j < pocketed; j++)
        {
            TurnPocketed.Add(input.ReadInt());
        }

        var inArea = input.ReadInt();

        for (var valueIndex = 0; valueIndex < inArea; valueIndex++)
        {
            TurnInArea.Add(input.ReadInt());
        }

        Cleared = false;
    }

    /// <summary>Java <c>read(YIPoint[])</c>.</summary>
    public void Read(YIPoint[] points)
    {
        TurnCollided = true;
        SideCollided = false;
        FirstCollidedBall = -1;
        TurnPocketed.Clear();

        foreach (var point in points)
        {
            TurnInArea.Add(point.X.Raw);
            TurnInArea.Add(point.Y.Raw);
        }

        Cleared = false;
    }

    public void Reset()
    {
        SideCollided = false;
        TurnCollided = false;
        FirstCollidedBall = -1;
        TurnPocketed.Clear();
        TurnInArea.Clear();
        Cleared = true;
    }

    public void Write(WireWriter output)
    {
        output.WriteBoolean(TurnCollided);
        output.WriteBoolean(SideCollided);
        output.WriteInt(FirstCollidedBall);
        output.WriteInt(TurnPocketed.Count);

        for (var i = 0; i < TurnPocketed.Count; i++)
        {
            output.WriteInt(TurnPocketed[i]);
        }

        output.WriteInt(TurnInArea.Count);

        for (var j = 0; j < TurnInArea.Count; j++)
        {
            output.WriteInt(TurnInArea[j]);
        }
    }
}
