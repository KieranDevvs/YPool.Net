namespace YPool.Common.Protocol.Wire;

/// <summary>Port of the legacy <c>common.io.YData</c> interface (DataInput/DataOutput serialisation).</summary>
public interface IWireSerializable
{
    void Read(WireReader input);

    void Write(WireWriter output);
}
