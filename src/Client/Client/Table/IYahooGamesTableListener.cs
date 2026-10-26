using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>Java <c>y.ycontrols.YahooGamesTableListener</c>: <see cref="IYahooTableListener"/> for game tables.</summary>
public interface IYahooGamesTableListener : IYahooTableListener
{
    /// <summary>Java <c>handeHide</c> (sic): the player is leaving the table.</summary>
    void HandleHide();

    /// <summary>Java <c>handleAddId</c>: a player joined the table.</summary>
    void HandleAddId(Id id);

    /// <summary>Java <c>handleStand</c>: the player in seat <paramref name="index"/> stood up.</summary>
    void HandleStand(int index);

    /// <summary>Java <c>handleUpdateTitle</c>: the host changed (the host's name).</summary>
    void HandleUpdateTitle(string text);

    /// <summary>Java <c>tg</c>: may the player leave the table now (asked by <c>exit</c>)?</summary>
    bool CanExit();

    /// <summary>Java <c>ug</c>: may the player stand up now (asked by <c>stand</c>)?</summary>
    bool CanStand();
}
