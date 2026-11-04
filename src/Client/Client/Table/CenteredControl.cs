using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>Java <c>y.ycontrols._cls114</c>: a control (placed absolutely) that centres itself in its parent at its preferred size.</summary>
public class CenteredControl : YahooControl
{
    public override void Layout()
    {
        base.Layout();
        SetLocation((Parent!.Width - GetPreferredWidth()) / 2, (Parent!.Height - GetPreferredHeight()) / 2);
    }
}
