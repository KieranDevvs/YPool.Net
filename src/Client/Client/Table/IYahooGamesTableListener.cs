using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary><see cref="IYahooTableListener"/> for game tables.</summary>
public interface IYahooGamesTableListener : IYahooTableListener
{
    /// <summary>The player is leaving the table.</summary>
    void HandleHide();

    /// <summary>A player joined the table.</summary>
    void HandleAddId(Id id);

    /// <summary>The player in seat <paramref name="index"/> stood up.</summary>
    void HandleStand(int index);

    /// <summary>The host changed (the host's name).</summary>
    void HandleUpdateTitle(string text);

    /// <summary>May the player leave the table now (asked by <see cref="PoolTableWindow.Exit"/>)?</summary>
    bool CanExit();

    /// <summary>May the player stand up now (asked by <see cref="PoolTableWindow.Stand"/>)?</summary>
    bool CanStand();
}
