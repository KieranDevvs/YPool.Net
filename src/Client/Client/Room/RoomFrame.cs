using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>The room's window: the applet's container, whose unhandled events go to the applet.</summary>
public sealed class RoomFrame(RoomApplet applet) : YahooFrame("", false, applet.Processor)
{
    public override bool HandleEvent(UiEvent e) => applet.HandleEvent(e) || base.HandleEvent(e);

    protected override void Close() => applet.ExitGames();
}
