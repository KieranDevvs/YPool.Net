using System.Collections.Generic;
using YPool.Client.Toolkit.Input;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// A helper the table window notifies of its
/// life cycle and gives first refusal on each table message.
/// </summary>
public interface IYahooTableListener
{
    void HandleClose();

    /// <summary>The window content exists; show it.</summary>
    void HandleCreateFrame();

    /// <summary>An event the table's controls didn't handle.</summary>
    bool HandleEvent(UiEvent uiEvent);

    /// <summary>Every table tick.</summary>
    void HandleIterate();

    /// <summary>A table message (code, then its body); true if consumed.</summary>
    bool HandleParseData(byte code, JavaDataReader input);

    void HandleSetProperties(IReadOnlyDictionary<string, string> properties);

    /// <summary>A game started.</summary>
    void HandleStart();

    /// <summary>The game ended (with the game's result data).</summary>
    void HandleStop(IWireSerializable? data);

    /// <summary>The table is being set up (called before its window content exists).</summary>
    void Initialize();

    /// <summary>The turn clock ticked (milliseconds left, at least 0).</summary>
    void HandleTick(int remainingMilliseconds);
}
