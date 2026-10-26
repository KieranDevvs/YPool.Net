using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>Java <c>y.ycontrols._cls114</c>: a control (placed absolutely) that centres itself in its parent at its preferred size.</summary>
public class CenteredControl : YahooControl
{
    public override void Layout()
    {
        base.Layout();
        SetLocation((GetParent()!.GetWidth() - GetPreferredWidth()) / 2, (GetParent()!.GetHeight() - GetPreferredHeight()) / 2);
    }
}
