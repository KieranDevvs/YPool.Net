namespace YPool.Client.Room;

/// <summary><c>y.controls.IdFrameHandler</c>.</summary>
public interface IIdFrameHandler
{
    /// <summary>Java <c>handleIdClick</c>: the frame's button was pressed with <paramref name="name"/> typed or picked.</summary>
    void HandleIdClick(string name, int table);
}
