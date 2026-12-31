using YPool.Client.Core.Text;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Room;

/// <summary>What the player reads when the server refuses something they asked.</summary>
internal static class RefusalTexts
{
    /// <param name="applet">The room, for its language.</param>
    /// <param name="table">The table's number.</param>
    /// <param name="why">What it was refused for.</param>
    /// <param name="name">Whom it was about, if anyone.</param>
    /// <returns>The text, or null if it isn't worth a word: the player has what they asked for, or sees on the table why not.</returns>
    public static string? Of(RoomApplet applet, int table, Refusal why, string name) =>
        Text(applet, why, applet.GetId(name)?.Caption ?? name) is { } text ? $"{applet.LookupString(TextId.TableColumn)} {table}: {text}" : null;

    private static string? Text(RoomApplet applet, Refusal why, string name) => why switch
    {
        Refusal.Closed => applet.UiText("refused_closed", "The table has closed."),
        Refusal.Barred => applet.UiText("refused_barred", "You were booted from this table."),
        Refusal.NotInvited => applet.UiText("refused_not_invited", "Only people the host has invited may do that."),
        Refusal.SeatTaken => applet.UiText("refused_seat_taken", "Someone else has taken that seat."),
        Refusal.SeatKept => applet.UiText("refused_seat_kept", "That seat is kept for its player until the game ends."),
        Refusal.GameRunning => applet.UiText("refused_game_running", "A game has already started."),
        Refusal.NobodyOpposite => applet.UiText("refused_nobody_opposite", "Your opponent has left their seat."),
        Refusal.NoGame => applet.UiText("refused_no_game", "That game has ended."),
        Refusal.AskedAlready => applet.UiText("refused_asked_already", "You have already asked."),
        Refusal.RefusedAlready => applet.UiText("refused_refused_already", "Your opponent has refused. You can ask again after the next shot."),
        Refusal.NoRequest => applet.UiText("refused_no_request", "Your opponent isn't asking for that any more."),
        Refusal.NotYet => applet.UiText("refused_not_yet", "Your opponent hasn't kept you waiting long enough."),
        Refusal.NoForfeits => applet.UiText("refused_no_forfeits", "Nobody can be made to forfeit at this table."),
        Refusal.NotHost => applet.UiText("refused_not_host", "You are not the host."),
        Refusal.Yourself => applet.UiText("refused_yourself", "You can't do that to yourself."),
        Refusal.NotReached => applet.UiText("refused_not_reached", "Your invitation didn't reach {0}.", name),
        Refusal.NoInvitation => applet.UiText("refused_no_invitation", "The invitation doesn't count any more."),
        Refusal.RatedGameRunning => applet.UiText("refused_rated_game", "Nobody can be booted while a rated game is running."),
        _ => null,
    };
}
