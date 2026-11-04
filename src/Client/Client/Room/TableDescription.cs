using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary><c>y.ycontrols.TableDescription</c>: a "Description:" label and box, for a new table's description.</summary>
public class TableDescription : YahooControl
{
    /// <summary>Java <c>td_a</c>.</summary>
    public readonly YahooTextBox TextBox;

    public TableDescription(TimerEngine timers, IStringLookup strings)
    {
        TextBox = new YahooTextBox(timers, 180);
        var label = new YahooLabel(strings.LookupString(0x665016b8));
        Add(label, 1, 1, 0, 0);
        Add(TextBox, 11, 0, 0, 1, 1, 1, 0);
    }

    /// <summary>Java <c>Qa</c>: adds the description (<c>dc</c>) to the creator's properties, if one was typed.</summary>
    public void AddTo(TableCreator creator)
    {
        var description = TextTrimming.Trim(TextBox.GetText());

        if (description.Length > 0)
        {
            creator.AddProperty("dc", description);
        }
    }
}
