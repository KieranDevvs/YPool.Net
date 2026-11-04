using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Pool;

/// <summary>What <see cref="SelectTypeDialog"/> calls on its table (Java: <c>YahooPoolTable</c>).</summary>
public interface ISelectTypeDialogOwner
{
    /// <summary>Java <c>getApplet</c> (only its <c>lookupString</c> is used).</summary>
    IStringLookup GetApplet();

    /// <summary>Java <c>selectMyType</c>: the chooser's group, from the chooser's point of view.</summary>
    void SelectMyGroup(BallGroup group);
}
