using System.Collections.Generic;
using YPool.Client.Toolkit.Input;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.yutils.YahooTableListener</c> (the table's "sit parsers"): a helper the table window notifies of its
/// life cycle and gives first refusal on each table message.
/// </summary>
public interface IYahooTableListener
{
    /// <summary>Java <c>handleClose</c>.</summary>
    void HandleClose();

    /// <summary>Java <c>handleCreateFrame</c>: the window content exists; show it.</summary>
    void HandleCreateFrame();

    /// <summary>Java <c>handleEvent</c>: an event the table's controls didn't handle.</summary>
    bool HandleEvent(UiEvent uiEvent);

    /// <summary>Java <c>handleIterate</c>: every table tick (Java <c>processMessages</c>).</summary>
    void HandleIterate();

    /// <summary>Java <c>handleParseData</c>: a table message (code, then its body); true if consumed.</summary>
    bool HandleParseData(byte code, WireReader input);

    /// <summary>Java <c>handleSetProperties</c>.</summary>
    void HandleSetProperties(IReadOnlyDictionary<string, string> properties);

    /// <summary>Java <c>handleStart</c>: a game started.</summary>
    void HandleStart();

    /// <summary>Java <c>handleStop</c>: the game ended (with the game's result data).</summary>
    void HandleStop(IWireSerializable? data);

    /// <summary>Java <c>im</c>: the table is being set up (called before its window content exists).</summary>
    void Initialize();

    /// <summary>Java <c>nm</c>: the turn clock ticked (milliseconds left, at least 0).</summary>
    void HandleTick(int remainingMilliseconds);
}
