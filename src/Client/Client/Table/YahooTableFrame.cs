using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// The table's window (with popup tables off, TableTitle opens one per
/// table). Closing it leaves the table; focus changes are reported to the table ('0' got, '1' lost).
/// </summary>
public class YahooTableFrame : YahooFrame
{
    private IGamesTable? _table;

    public YahooTableFrame(IGamesTable table)
        : base(table.Applet.Processor)
    {
        _table = table;
    }

    /// <summary>The game area and the status line under it (where the turn hints are).</summary>
    public override PixelRectangle? FocusArea
    {
        get
        {
            if (_table is null || Container is not { } container || _table.GameArea is not { Width: > 0, Height: > 0 } area || !IsIn(area, container))
            {
                return null;
            }

            var left = area.GetWorldLeft(container);
            var top = area.GetWorldTop(container);
            var right = left + area.Width;
            var bottom = top + area.Height;

            if (_table.GetTableControlContainer() is TableControlContainer { StatusLabel: { Width: > 0, Height: > 0 } status } && IsIn(status, container))
            {
                var statusLeft = status.GetWorldLeft(container);
                var statusTop = status.GetWorldTop(container);
                left = System.Math.Min(left, statusLeft);
                top = System.Math.Min(top, statusTop);
                right = System.Math.Max(right, statusLeft + status.Width);
                bottom = System.Math.Max(bottom, statusTop + status.Height);
            }

            return new PixelRectangle(left, top, right - left, bottom - top);
        }
    }

    /// <summary>
    /// The buttons beside the game (Start Game, Play Robot, Stand Up, Resign, Invite, Boot, Options, Help, Quit), those
    /// this table has, each enabled as its button is; running one presses the button.
    /// </summary>
    public override IReadOnlyList<FrameCommand> Commands
    {
        get
        {
            if (_table is not { } table || Container is not { } container)
            {
                return [];
            }

            var commands = new List<FrameCommand>();
            YahooButton?[] buttons =
            [
                table.StartGameButton, table.AutoButton, table.StandButton, table.ResignButton, table.InviteButton,
                table.BootButton, table.OptionsButton, table.HelpButton, table.QuitButton,
            ];

            foreach (var button in buttons)
            {
                if (button is not null && button.Caption.Length > 0 && IsIn(button, container))
                {
                    commands.Add(new FrameCommand(button.Caption, button.IsEnabled, () => Press(button)));
                }
            }

            return commands;
        }
    }

    /// <summary>What a click on the button does.</summary>
    private void Press(YahooButton button)
    {
        if (!button.IsEnabled)
        {
            return;
        }

        try
        {
            button.DoEvent(new ActionEvent(button));
        }
        catch (System.Exception exception)
        {
            Processor.HandleError(exception);
        }
    }

    /// <summary>The cue: the arrow keys turn it.</summary>
    public override void FocusGame()
    {
        if (_table?.GameArea is Pool.PoolArea area)
        {
            area.CueSprite.RequestFocus(true);
        }
    }

    /// <summary>The component is in the window's tree (so it has a place in it).</summary>
    private static bool IsIn(YahooComponent component, YahooContainer container)
    {
        var current = component;

        while (current is not null && current != container)
        {
            current = current.Parent;
        }

        return current is not null;
    }

    protected override void Close()
    {
        if (_table is not null)
        {
            _table.Exit();
            _table = null;
        }
    }

    protected override void DoGotFocus() => _table?.Send('0');

    protected override void DoLostFocus() => _table?.Send('1');
}
