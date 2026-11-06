using System.Collections.Generic;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Games;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// The cancel / save requests of a game. Asks the other player(s) to accept a
/// request (YesNoDialog → 'X' accept, save), stops a seated player from leaving or standing up during a game
/// (<see cref="AbortGameDialog"/>), and offers to force a player who left a rated timed game to forfeit
/// (<see cref="ForceForfeitDialog"/>).
/// </summary>
public class SaveCancel : IYahooGamesTableListener, IYesNoHandler
{
    /// <summary>We were watching when the game started (so leaving is free).</summary>
    private bool _enabled;

    private IGamesTable? _table;

    /// <summary>The open "accept to save and cancel?" question.</summary>
    private YesNoDialog? _acceptAndSaveDialog;

    /// <summary>The open "accept to cancel?" question.</summary>
    private YesNoDialog? _acceptOnlyDialog;

    public SaveCancel(IGamesTable table)
    {
        _enabled = false;
        _table = table;
    }

    /// <summary>The open "accept to save and cancel?" question.</summary>
    public YesNoDialog? AcceptAndSaveDialog => _acceptAndSaveDialog;

    /// <summary>The open "accept to cancel?" question.</summary>
    public YesNoDialog? AcceptOnlyDialog => _acceptOnlyDialog;

    /// <summary>The seat whose turn it is, or -1.</summary>
    private int GetCurrentTurn()
    {
        for (var i = 0; i < _table!.SeatCount; i++)
        {
            if (_table.GetGame().IsCurrentTurn(i))
            {
                return i;
            }
        }

        return -1;
    }

    public void HandleHide()
    {
    }

    public void HandleAddId(Id id)
    {
    }

    public void HandleClose() => _table = null;

    public void HandleCreateFrame()
    {
    }

    public bool HandleEvent(UiEvent e) => false;

    public void HandleIterate()
    {
    }

    public void HandleNo(YesNoDialog dialog)
    {
        if (dialog == _acceptAndSaveDialog)
        {
            _table!.Send('X', 0, 1);
            _acceptAndSaveDialog = null;
        }
        else if (dialog == _acceptOnlyDialog)
        {
            _table!.Send('X', 0, 0);
            _acceptOnlyDialog = null;
        }
    }

    /// <summary>'=' (seat, save?): a player asked to cancel (and save) the game.</summary>
    public bool HandleParseData(byte code, JavaDataReader input)
    {
        if (code == '=')
        {
            var sitIndex = input.ReadByte();
            var flag = input.ReadBoolean();
            HandleCancelRequest(sitIndex, flag);

            return true;
        }

        return false;
    }

    /// <summary>
    /// The handling of a '=' message: logs "*** Save requested" / "*** Cancel requested", then, if we
    /// sit in another seat, <see cref="ShowCancelRequestDialog"/>. (The <c>PoolTableClient</c> already logs and
    /// filters; a window wired to its <c>CancelRequested</c> event calls <see cref="ShowCancelRequestDialog"/>.)
    /// </summary>
    public void HandleCancelRequest(int sitIndex, bool save)
    {
        _table!.LogMessage(save ? _table.Applet.LookupString(TextId.SaveRequested) : _table.Applet.LookupString(TextId.CancelRequested), RgbColor.Blue);

        if (_table.MySitIndex >= 0 && sitIndex != _table.MySitIndex)
        {
            ShowCancelRequestDialog(sitIndex, save);
        }
    }

    /// <summary>Asks us to accept the cancel (and save) request of seat <paramref name="sitIndex"/> (one question of each kind at a time).</summary>
    public void ShowCancelRequestDialog(int sitIndex, bool save)
    {
        var applet = _table!.Applet;
        var sitTypeText = SitTypeToString(sitIndex);

        if (save)
        {
            _acceptAndSaveDialog ??= new YesNoDialog(applet, _table.GetTableControlContainer(),
                $"{applet.LookupString(TextId.YourSpace)}{sitTypeText}{applet.LookupString(TextId.HasRequestedSave)}", this);
        }
        else
        {
            _acceptOnlyDialog ??= new YesNoDialog(applet, _table.GetTableControlContainer(),
                $"{applet.LookupString(TextId.YourSpace)}{sitTypeText}{applet.LookupString(TextId.HasRequestedCancel)}", this);
        }
    }

    public void HandleSetProperties(IReadOnlyDictionary<string, string> properties)
    {
    }

    public void HandleStand(int index)
    {
        var table = _table!;

        if (table.GetGame().Running && table.MySitIndex >= 0 && index != table.MySitIndex
            && Game.IsRated(table.Properties) && Game.HaveTimePerMove(table.Properties))
        {
            var applet = table.Applet;
            var text = SitTypeToString(index);

            if (table.GetGame().IsCurrentTurn(index) && !table.IsTicking)
            {
                ShowForceForfeitDialog(index);
            }
            else
            {
                _ = new OkDialog(table.GetTableControlContainer(),
                    $"{applet.LookupString(TextId.YourSpace)}{text}{applet.LookupString(TextId.HasLeftUnfinishedRatedGame)}"
                    + $"{(table.GetGame().IsCurrentTurn(table.MySitIndex) ? applet.LookupString(TextId.MakeYourMoveAndIf) : applet.LookupString(TextId.If))}"
                    + $"{applet.LookupString(TextId.SpaceYourSpace)}{text}{applet.LookupString(TextId.DoesNotReturnForceResignation)}",
                    applet);
            }
        }
    }

    public void HandleStart() => _enabled = _table!.MySitIndex < 0;

    public void HandleStop(IWireSerializable? data) => _enabled = false;

    public void HandleUpdateTitle(string text)
    {
    }

    public void HandleYes(YesNoDialog dialog)
    {
        if (dialog == _acceptAndSaveDialog)
        {
            _table!.Send('X', 1, 1);
            _acceptAndSaveDialog = null;
        }
        else if (dialog == _acceptOnlyDialog)
        {
            _table!.Send('X', 1, 0);
            _acceptOnlyDialog = null;
        }
    }

    public void Initialize()
    {
    }

    /// <summary>
    /// May we leave / stand up now? Not while seated at a numbered table before its first
    /// game finished, nor while seated in a rated game in progress that we didn't start out watching: then the
    /// <see cref="AbortGameDialog"/> opens instead.
    /// </summary>
    public bool IsEnabled()
    {
        var table = _table!;
        var flag = table.Number > 0 && table.FinishedGameCount == 0;

        if ((table.MySitIndex >= 0 && flag) || (table.GetGame().Running && Game.IsRated(table.Properties)
            && table.MySitIndex >= 0 && !_enabled))
        {
            _ = new AbortGameDialog(table);
            return false;
        }

        return true;
    }

    /// <summary>When the clock of the player whose turn it is runs out, offer to force them to forfeit.</summary>
    public void HandleTick(int remainingMs)
    {
        var table = _table!;
        var currentTurn = GetCurrentTurn();

        if (remainingMs == 0 && table.MySitIndex >= 0 && !table.GetGame().IsCurrentTurn(table.MySitIndex)
            && Game.IsRated(table.Properties) && Game.HaveTimePerMove(table.Properties) && currentTurn >= 0)
        {
            ShowForceForfeitDialog(currentTurn);
        }
    }

    private void ShowForceForfeitDialog(int index)
    {
        if (Game.CanForceForfeit(_table!.Properties))
        {
            _ = new ForceForfeitDialog(_table, SitTypeToString(index), index);
        }
    }

    /// <summary>"your opponent", or "your partner" for a partner's seat.</summary>
    internal string SitTypeToString(int index)
    {
        var table = _table!;
        return !table.GetGame().HasPartner || table.MySitIndex % 2 != index % 2
            ? table.Applet.LookupString(TextId.Opponent)
            : table.Applet.LookupString(TextId.Partner);
    }

    public bool CanExit() => IsEnabled();

    public bool CanStand() => IsEnabled();
}
