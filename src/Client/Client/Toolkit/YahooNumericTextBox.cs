using YPool.Client.Awt;

namespace YPool.Client.Toolkit;

/// <summary><c>y.controls.YahooNumericTextBox</c>: a text box that refuses typing beyond 2 characters.</summary>
public class YahooNumericTextBox(TimerEngine timers, string text, int textWidth) : YahooTextBox(timers, text, textWidth)
{
    public override bool ProcessEvent(JEvent e)
    {
        var before = GetText();
        var handled = base.ProcessEvent(e);

        if (e.Id == JEvent.KeyPress)
        {
            if (GetText().Length > 2)
            {
                SetText(before);
            }
        }

        return handled;
    }
}
