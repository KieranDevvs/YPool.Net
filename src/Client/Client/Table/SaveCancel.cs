using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Games;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols.SaveCancel</c>: the cancel / save requests of a game. Asks the other player(s) to accept a
/// request (YesNoDialog → 'X' accept, save), stops a seated player from leaving or standing up during a game
/// (<see cref="AbortGameDialog"/>), and offers to force a player who left a rated timed game to forfeit
/// (<see cref="ForceForfeitDialog"/>).
/// </summary>
public class SaveCancel : IYahooGamesTableListener, IYesNoHandler
{
    /// <summary>Java <c>enabled</c>: we were watching when the game started (so leaving is free).</summary>
    private bool _enabled;

    /// <summary>Java <c>table</c>.</summary>
    private IGamesTable? _table;

    /// <summary>Java <c>acceptAndSaveDialog</c>: the open "accept to save and cancel?" question.</summary>
    private YesNoDialog? _acceptAndSaveDialog;

    /// <summary>Java <c>acceptOnlyDialog</c>: the open "accept to cancel?" question.</summary>
    private YesNoDialog? _acceptOnlyDialog;

    public SaveCancel(IGamesTable table)
    {
        _enabled = false;
        _table = table;
    }

    /// <summary>The open "accept to save and cancel?" question (Java <c>acceptAndSaveDialog</c>).</summary>
    public YesNoDialog? AcceptAndSaveDialog => _acceptAndSaveDialog;

    /// <summary>The open "accept to cancel?" question (Java <c>acceptOnlyDialog</c>).</summary>
    public YesNoDialog? AcceptOnlyDialog => _acceptOnlyDialog;

    /// <summary>Java <c>getCurrentTurn</c>: the seat whose turn it is, or -1.</summary>
    private int GetCurrentTurn()
    {
        for (var i = 0; i < _table!.GetSeatCount(); i++)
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

    /// <summary>Java <c>handleParseData</c>: '=' (seat, save?): a player asked to cancel (and save) the game.</summary>
    public bool HandleParseData(byte code, WireReader input)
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
    /// The body of Java <c>handleParseData('=')</c>: logs "*** Save requested" / "*** Cancel requested", then, if we
    /// sit in another seat, <see cref="ShowCancelRequestDialog"/>. (The C# <c>PoolTableClient</c> already logs and
    /// filters; a window wired to its <c>CancelRequested</c> event calls <see cref="ShowCancelRequestDialog"/>.)
    /// </summary>
    public void HandleCancelRequest(int sitIndex, bool save)
    {
        _table!.LogMessage(save ? _table.Applet.LookupString(0x6650008f) : _table.Applet.LookupString(0x665000ab), RgbColor.Blue);

        if (_table.GetMySitIndex() >= 0 && sitIndex != _table.GetMySitIndex())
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
                $"{applet.LookupString(0x665000b1)}{sitTypeText}{applet.LookupString(0x66500091)}", this);
        }
        else
        {
            _acceptOnlyDialog ??= new YesNoDialog(applet, _table.GetTableControlContainer(),
                $"{applet.LookupString(0x665000b1)}{sitTypeText}{applet.LookupString(0x66500095)}", this);
        }
    }

    public void HandleSetProperties(IReadOnlyDictionary<string, string> properties)
    {
    }

    public void HandleStand(int index)
    {
        var table = _table!;

        if (table.GetGame().Running && table.GetMySitIndex() >= 0 && index != table.GetMySitIndex()
            && Game.IsRated(table.GetProperties()) && Game.HaveTimePerMove(table.GetProperties()))
        {
            var applet = table.Applet;
            var text = SitTypeToString(index);

            if (table.GetGame().IsCurrentTurn(index) && !table.IsTicking())
            {
                ShowForceForfeitDialog(index);
            }
            else
            {
                _ = new OkDialog(table.GetTableControlContainer(),
                    $"{applet.LookupString(0x665000b1)}{text}{applet.LookupString(0x665000b4)}"
                    + $"{(table.GetGame().IsCurrentTurn(table.GetMySitIndex()) ? applet.LookupString(0x6650008a) : applet.LookupString(0x665000ba))}"
                    + $"{applet.LookupString(0x66500093)}{text}{applet.LookupString(0x6650008e)}",
                    applet);
            }
        }
    }

    public void HandleStart() => _enabled = _table!.GetMySitIndex() < 0;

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
    /// Java <c>isEnabled</c>: may we leave / stand up now? Not while seated at a numbered table before its first
    /// game finished, nor while seated in a rated game in progress that we didn't start out watching: then the
    /// <see cref="AbortGameDialog"/> opens instead.
    /// </summary>
    public bool IsEnabled()
    {
        var table = _table!;
        var flag = table.GetNumber() > 0 && table.GetFinishedGameCount() == 0;

        if ((table.GetMySitIndex() >= 0 && flag) || (table.GetGame().Running && Game.IsRated(table.GetProperties())
            && table.GetMySitIndex() >= 0 && !_enabled))
        {
            _ = new AbortGameDialog(table);
            return false;
        }

        return true;
    }

    /// <summary>Java <c>nm</c>: when the clock of the player whose turn it is runs out, offer to force them to forfeit.</summary>
    public void HandleTick(int remainingMs)
    {
        var table = _table!;
        var currentTurn = GetCurrentTurn();

        if (remainingMs == 0 && table.GetMySitIndex() >= 0 && !table.GetGame().IsCurrentTurn(table.GetMySitIndex())
            && Game.IsRated(table.GetProperties()) && Game.HaveTimePerMove(table.GetProperties()) && currentTurn >= 0)
        {
            ShowForceForfeitDialog(currentTurn);
        }
    }

    /// <summary>Java <c>showForceForfeitDialog</c>.</summary>
    private void ShowForceForfeitDialog(int index)
    {
        if (Game.CanForceForfeit(_table!.GetProperties()))
        {
            _ = new ForceForfeitDialog(_table, SitTypeToString(index), index);
        }
    }

    /// <summary>Java <c>sitTypeToString</c>: "your opponent", or "your partner" for a partner's seat.</summary>
    internal string SitTypeToString(int index)
    {
        var table = _table!;
        return !table.GetGame().HasPartner() || table.GetMySitIndex() % 2 != index % 2
            ? table.Applet.LookupString(0x66500098)
            : table.Applet.LookupString(0x665000b8);
    }

    public bool CanExit() => IsEnabled();

    public bool CanStand() => IsEnabled();
}
