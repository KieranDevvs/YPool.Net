using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Room;

/// <summary>
/// Pick a player, by typing a name or choosing one from a list, for a table (used to
/// invite and to boot). The button (captioned like the frame) passes the name and the table to the handler.
/// </summary>
public class IdFrame : YahooFrame
{
    /// <summary>What <see cref="Open"/> was given.</summary>
    private int _table;

    /// <summary>The button that picks the name.</summary>
    private readonly YahooButton _okButton;

    /// <summary>The frame is kept (hidden) after use rather than disposed.</summary>
    private readonly bool _keepOpen;

    private readonly IIdFrameHandler _handler;

    /// <param name="handler">Gets the name picked.</param>
    /// <param name="processor">The frame's processor.</param>
    /// <param name="strings">For the captions.</param>
    /// <param name="list">The players to choose from (items whose data is an <see cref="Id"/>).</param>
    /// <param name="caption">The frame's title and its button's caption.</param>
    /// <param name="keepOpen">Hide rather than dispose after use (and on close).</param>
    public IdFrame(IIdFrameHandler handler, Processor processor, IStringLookup strings, YahooListBox list, string caption, bool keepOpen)
        : base(caption, !keepOpen, processor)
    {
        NameBox = new YahooTextBox(processor.Timers, 100);
        _keepOpen = keepOpen;
        List = list;
        _handler = handler;

        Container!.Add(new YahooLabel(strings.LookupString(TextId.EnterName)), 1, 1, 0, 0);
        Container.Add(NameBox, 1, 1, 1, 0);
        Container.Add(new YahooLabel(strings.LookupString(TextId.Or)), 2, 1, 0, 1);
        Container.Add(new YahooLabel(strings.LookupString(TextId.SelectFromList)), 2, 1, 0, 2);
        Container.Add(list, 2, 1, 0, 3, true);

        var buttons = new YahooControl(1);
        Container.Add(buttons, 2, 1, 0, 4);
        buttons.Add(_okButton = new YahooButton(caption), 0, 0, 2);
        var cancel = new YahooButton(strings.LookupString(TextId.IdFrameCancel));
        SetDefaultAction(cancel);
        buttons.Add(cancel, 1, 0, 2);
        CancelButton = cancel;

        Pack();
    }

    /// <summary>The list to choose from.</summary>
    public YahooListBox List { get; }

    /// <summary>The name box.</summary>
    public YahooTextBox NameBox { get; }

    /// <summary>The button that picks the name.</summary>
    public YahooButton OkButton => _okButton;

    /// <summary>The Cancel button (the frame's default action: it closes the frame).</summary>
    public YahooButton CancelButton { get; }

    /// <summary>The table <see cref="Open"/> was given.</summary>
    public int Table => _table;

    public override bool Action(ActionEvent e)
    {
        if (e.Target == _okButton)
        {
            var name = TextTrimming.Trim(NameBox.GetText());
            _handler.HandleIdClick(name, _table);
            SetVisible(false);

            if (!_keepOpen)
            {
                Dispose();
            }

            return true;
        }

        return false;
    }

    public override bool HandleEvent(UiEvent e)
    {
        if (e.Target == List && e is ListSelectEvent)
        {
            if (List.Selected is { } item)
            {
                var id = (Id)item.Data!;
                NameBox.SetText(id.Caption);
            }

            return true;
        }

        return base.HandleEvent(e);
    }

    /// <summary>Shows the frame for <paramref name="table"/>.</summary>
    public virtual void Open(int table)
    {
        _table = table;
        SetVisible(true);
    }
}
