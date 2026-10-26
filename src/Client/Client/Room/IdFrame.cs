using YPool.Client.Awt;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>
/// <c>y.controls.IdFrame</c>: pick a player, by typing a name or choosing one from a list, for a table (used to
/// invite and to boot). The button (captioned like the frame) passes the name and the table to the handler.
/// </summary>
public class IdFrame : YahooFrame
{
    /// <summary>Java <c>table</c>: what <see cref="Open"/> was given.</summary>
    private int _table;

    /// <summary>Java <c>e</c>: the button that picks the name.</summary>
    private readonly YahooButton _okButton;

    /// <summary>Java <c>g</c>: the frame is kept (hidden) after use rather than disposed.</summary>
    private readonly bool _keepOpen;

    /// <summary>Java <c>handler</c>.</summary>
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

        Container!.Add(new YahooLabel(strings.LookupString(0x665000bf)), 1, 1, 0, 0); // Enter Name:
        Container.Add(NameBox, 1, 1, 1, 0);
        Container.Add(new YahooLabel(strings.LookupString(0x665000c1)), 2, 1, 0, 1); // - or -
        Container.Add(new YahooLabel(strings.LookupString(0x665000c0)), 2, 1, 0, 2); // Select From List
        Container.Add(list, 2, 1, 0, 3, true);

        var buttons = new YahooControl(1);
        Container.Add(buttons, 2, 1, 0, 4);
        buttons.Add(_okButton = new YahooButton(caption), 0, 0, 2);
        var cancel = new YahooButton(strings.LookupString(0x66500168)); // Cancel
        SetDefaultAction(cancel);
        buttons.Add(cancel, 1, 0, 2);
        CancelButton = cancel;

        Pack();
    }

    /// <summary>Java <c>if_c</c>: the list to choose from.</summary>
    public YahooListBox List { get; }

    /// <summary>Java <c>d</c>: the name box.</summary>
    public YahooTextBox NameBox { get; }

    /// <summary>The button that picks the name (Java <c>e</c>).</summary>
    public YahooButton OkButton => _okButton;

    /// <summary>The Cancel button (the frame's default action: it closes the frame).</summary>
    public YahooButton CancelButton { get; }

    /// <summary>The table <see cref="Open"/> was given.</summary>
    public int Table => _table;

    public override bool Action(JEvent e, object? arg)
    {
        if (e.Target == _okButton)
        {
            var name = TableDescription.JavaTrim(NameBox.GetText());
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

    public override bool HandleEvent(JEvent e)
    {
        if (e.Target == List && e.Id == JEvent.ListSelect)
        {
            if (List.GetSelected() is { } item)
            {
                var id = (Id)item.Data!;
                NameBox.SetText(id.Caption);
            }

            return true;
        }

        return base.HandleEvent(e);
    }

    /// <summary>Java <c>open</c>: shows the frame for <paramref name="table"/>.</summary>
    public virtual void Open(int table)
    {
        _table = table;
        SetVisible(true);
    }
}
