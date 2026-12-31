using System;
using YPool.Client.Core.Text;
using YPool.Client.Toolkit.Dialogs;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Table;

/// <summary>
/// The questions about ending a game before its time: the opponent asks to cancel it, they have kept us waiting too long, or we want to
/// leave a rated game of ours. Each is open only while the table, as the last news had it, still allows the answers.
/// </summary>
public sealed class EndingQuestions(IGamesTable table) : IYesNoHandler
{
    /// <summary>The request that <see cref="CancelQuestion"/> is about.</summary>
    private int _request;

    /// <summary>The game we have forfeited, which the server may not have heard yet.</summary>
    private int _forfeited;

    /// <summary>We may end the game alone, and have been told so.</summary>
    private bool _isOffered;

    /// <summary>The opponent has left their seat in a rated game, and we have been told so.</summary>
    private bool _isLeftAlone;

    /// <summary>"Your opponent has requested that this game be canceled. Is this acceptable?"</summary>
    public YesNoDialog? CancelQuestion { get; private set; }

    /// <summary>The offer to end the game without the opponent.</summary>
    public ForceForfeitDialog? EndAloneQuestion { get; private set; }

    /// <summary>"You are quitting an unfinished rated game".</summary>
    public AbortGameDialog? LeaveQuestion { get; private set; }

    /// <summary>"Your opponent has left an unfinished rated game".</summary>
    public OkDialog? LeftMessage { get; private set; }

    /// <summary>
    /// Whether we may go at once. If that would leave a rated game of ours, we are asked first, and go only if we forfeit it.
    /// </summary>
    /// <param name="kind">Standing up, leaving the table or leaving the room.</param>
    /// <param name="leave">Goes.</param>
    public bool MayGo(TableCommandKind kind, Action leave)
    {
        var game = table.State.GameNumber;

        if (!Asks(kind))
        {
            return true;
        }

        LeaveQuestion?.Close();
        LeaveQuestion = new AbortGameDialog(table, () =>
        {
            _forfeited = game;
            leave();
        });

        return false;
    }

    /// <summary>Whether we would be asked first.</summary>
    public bool Asks(TableCommandKind kind) => table.AsksFirst(kind) && _forfeited != table.State.GameNumber;

    /// <summary>There may be news of the table: opens and closes the questions as it now stands.</summary>
    public void Follow()
    {
        FollowRequest();
        FollowOffer();
        FollowOpponent();

        if (LeaveQuestion is not null && !table.AsksFirst(TableCommandKind.Leave))
        {
            LeaveQuestion.Close();
            LeaveQuestion = null;
        }

        LeaveQuestion?.Follow();

        if (table.ResignDialog is { } resign && !table.MayAsk(TableCommandKind.Resign))
        {
            resign.Close();
            table.ResignDialog = null;
        }

        (table.ResignDialog as ResignDialog)?.Follow();
    }

    private void FollowRequest()
    {
        var request = table.MySitIndex >= 0 && !table.State.Settings.Training ? OpponentsSeat().Request : 0;

        if (request != 0 && !table.MayAsk(TableCommandKind.Agree, request))
        {
            request = 0;
        }

        if (request == _request)
        {
            return;
        }

        CancelQuestion?.Close();
        CancelQuestion = null;
        _request = request;

        if (request != 0)
        {
            var applet = table.Applet;
            CancelQuestion = new YesNoDialog(applet, table.GetTableControlContainer(),
                applet.UiText("opponent_asks_cancel", "Your opponent has requested that this game be canceled.\nIs this acceptable?"), this, title: table.TitleOf(""));
        }
    }

    private void FollowOffer()
    {
        var isOffered = table.MayAsk(TableCommandKind.CancelAlone);

        if (isOffered == _isOffered)
        {
            return;
        }

        _isOffered = isOffered;
        EndAloneQuestion?.Close();
        EndAloneQuestion = null;

        if (isOffered)
        {
            // What the message about their leaving promised has come.
            LeftMessage?.Close();
            LeftMessage = null;
            OfferToEndAlone();
        }
    }

    /// <summary>Asks how to end the game without the opponent.</summary>
    public void OfferToEndAlone()
    {
        if (!_isOffered)
        {
            return;
        }

        EndAloneQuestion?.Close();
        EndAloneQuestion = new ForceForfeitDialog(table, table.NameInSeat(OpponentsSeatNumber), OpponentsSeat().Sitter == TableRules.Nobody);
    }

    private void FollowOpponent()
    {
        var state = table.State;
        var isLeftAlone = table.MySitIndex >= 0 && state.Settings.Rated && TableRules.IsConfirmed(state) && OpponentsSeat().Sitter == TableRules.Nobody;

        if (isLeftAlone == _isLeftAlone)
        {
            return;
        }

        _isLeftAlone = isLeftAlone;
        LeftMessage?.Close();
        LeftMessage = null;

        if (isLeftAlone && !_isOffered)
        {
            LeftMessage = new OkDialog(table.GetTableControlContainer(), OpponentLeft(), table.Applet, table.TitleOf(table.Applet.LookupString(TextId.AlertDialogTitle)));
        }
    }

    private string OpponentLeft()
    {
        var applet = table.Applet;

        if (!table.State.Settings.Forfeits)
        {
            return applet.UiText("opponent_left_cancel", "{0} has left an unfinished rated game.\nIf they don't return, you will be able to cancel it.", table.NameInSeat(OpponentsSeatNumber));
        }

        return table.State.Game.Turn == table.MySitIndex
            ? applet.UiText("opponent_left_our_turn",
                "Your opponent has left an unfinished rated game.\nMake your move and if your opponent does not return, you\nwill be given the option to force a resignation.")
            : applet.UiText("opponent_left",
                "Your opponent has left an unfinished rated game.\nIf your opponent does not return, you\nwill be given the option to force a resignation.");
    }

    private int OpponentsSeatNumber => PoolRules.OtherSeat(table.MySitIndex);

    private Seat OpponentsSeat() => TableRules.SeatAt(table.State, OpponentsSeatNumber);

    void IYesNoHandler.HandleYes(YesNoDialog dialog) => Answer(dialog, accept: true);

    void IYesNoHandler.HandleNo(YesNoDialog dialog) => Answer(dialog, accept: false);

    /// <summary>The question closes itself. It isn't asked again unless there is a new request.</summary>
    private void Answer(YesNoDialog dialog, bool accept)
    {
        if (dialog == CancelQuestion)
        {
            CancelQuestion = null;
            table.AnswerCancel(accept);
        }
    }
}
