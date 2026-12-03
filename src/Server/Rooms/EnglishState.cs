using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Server.Rooms;

/// <summary>Where the shooter is hitting the cue ball (spin).</summary>
public sealed class EnglishState
{
    public YIPoint Position { get; } = new();

    public void Set(int x, int y) => Position.SetCoordinates(Fixed.FromRaw(x), Fixed.FromRaw(y));

    public void Write(ServerMessage message) => message.Int(Position.X.Raw).Int(Position.Y.Raw);
}
