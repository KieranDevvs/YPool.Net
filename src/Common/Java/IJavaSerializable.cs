namespace YPool.Common.Java;

/// <summary>Port of the legacy <c>common.io.YData</c> interface (DataInput/DataOutput serialisation).</summary>
public interface IJavaSerializable
{
    void Read(JavaDataReader input);

    void Write(JavaDataWriter output);
}
