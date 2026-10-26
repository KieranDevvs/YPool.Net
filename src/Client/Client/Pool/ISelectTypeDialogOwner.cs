using YPool.Client.Toolkit;

namespace YPool.Client.Pool;

/// <summary>What <see cref="SelectTypeDialog"/> calls on its table (Java: <c>YahooPoolTable</c>).</summary>
public interface ISelectTypeDialogOwner
{
    /// <summary>Java <c>getApplet</c> (only its <c>lookupString</c> is used).</summary>
    IStringLookup GetApplet();

    /// <summary>Java <c>selectMyType</c>: 1024 solids, 2048 stripes (from the chooser's point of view).</summary>
    void SelectMyType(int type);
}
