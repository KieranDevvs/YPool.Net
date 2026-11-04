namespace YPool.Common.Protocol.Wire;

/// <summary>An object that reads and writes itself in the wire format (<see cref="WireReader"/>/<see cref="WireWriter"/>).</summary>
public interface IWireSerializable
{
    void Read(WireReader input);

    void Write(WireWriter output);
}
