using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary><c>y.controls.YahooNumericTextBox</c>: a text box that refuses typing beyond 2 characters.</summary>
public class YahooNumericTextBox(TimerEngine timers, string text, int textWidth) : YahooTextBox(timers, text, textWidth)
{
    public override bool ProcessEvent(UiEvent e)
    {
        var before = GetText();
        var handled = base.ProcessEvent(e);

        if (e is KeyEvent { Kind: KeyEventKind.Press })
        {
            if (GetText().Length > 2)
            {
                SetText(before);
            }
        }

        return handled;
    }
}
