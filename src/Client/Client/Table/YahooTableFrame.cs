using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// The table's window (with popup tables off, TableTitle opens one per
/// table). Closing it leaves the table; the others at the table are told when it gets or loses the focus.
/// </summary>
public class YahooTableFrame : YahooFrame
{
    private readonly IGamesTable _table;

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
            if (Container is not { } container || _table.GameArea is not { Width: > 0, Height: > 0 } area || !IsIn(area, container))
            {
                return null;
            }

            // The page shows the seats, the clock, the spin ball, the power bar and the status line itself.
            if (WindowSystem is { HasPhoneScreen: true } && area is Pool.PoolArea { PoolAimer: { Width: > 0, Height: > 0 } table } && IsIn(table, container))
            {
                return new PixelRectangle(table.GetWorldLeft(container), table.GetWorldTop(container), table.Width, table.Height);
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
    /// The buttons beside the game (Start Game, Stand Up, Resign, Force Forfeit, Invite, Boot, Options, Help, Quit), those
    /// this table has, each enabled as its button is; running one presses the button.
    /// </summary>
    public override IReadOnlyList<FrameCommand> Commands
    {
        get
        {
            if (Container is not { } container)
            {
                return [];
            }

            var commands = new List<FrameCommand>();
            YahooButton?[] buttons =
            [
                _table.StartGameButton, _table.StandButton, _table.ResignButton, _table.EndAloneButton, _table.InviteButton,
                _table.BootButton, _table.OptionsButton, _table.HelpButton, _table.QuitButton,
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
        if (_table.GameArea is Pool.PoolArea area)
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

    /// <summary>
    /// Leaves the table. It may ask first, and stay: the window lets go of nothing until the table has closed (<see cref="TableTitle.HandleClose"/>).
    /// </summary>
    protected override void Close() => _table.Exit();

    protected override void DoGotFocus() => _table.SetFocus(true);

    protected override void DoLostFocus() => _table.SetFocus(false);
}
