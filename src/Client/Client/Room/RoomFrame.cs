using YPool.Client.Awt;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>The room's window: the applet's container, whose unhandled events go to the applet.</summary>
public sealed class RoomFrame(RoomApplet applet) : YahooFrame("", false, applet.Processor)
{
    public override bool HandleEvent(JEvent e) => applet.HandleEvent(e) || base.HandleEvent(e);

    protected override void Close() => applet.CloseRoom();
}
