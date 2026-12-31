using YPool.Common.Protocol.Wire;

namespace YPool.Original;

/// <summary>
/// An object that writes itself to an <see cref="IWireWriter"/> and reads itself back from an <see cref="IWireReader"/>:
/// in the game protocol (<see cref="WireWriter"/>) or the original's layout (<see cref="JavaDataWriter"/>).
/// </summary>
public interface IWireSerializable
{
    void Read(IWireReader input);

    void Write(IWireWriter output);
}
