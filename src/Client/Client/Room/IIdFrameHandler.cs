namespace YPool.Client.Room;

public interface IIdFrameHandler
{
    /// <summary>The frame's button was pressed with <paramref name="name"/> typed or picked.</summary>
    void HandleIdClick(string name, int table);
}
