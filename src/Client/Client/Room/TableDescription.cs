using YPool.Client.Core.Text;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>A "Description:" label and box, for a new table's description.</summary>
public class TableDescription : YahooControl
{
    public readonly YahooTextBox TextBox;

    public TableDescription(TimerEngine timers, IStringLookup strings)
    {
        TextBox = new YahooTextBox(timers, 180);
        var label = new YahooLabel(strings.LookupString(TextId.TableDescription));
        Add(label, 1, 1, 0, 0);
        Add(TextBox, 11, 0, 0, 1, 1, 1, 0);
    }

    /// <summary>What was typed.</summary>
    public string Text => TextTrimming.Trim(TextBox.GetText());
}
