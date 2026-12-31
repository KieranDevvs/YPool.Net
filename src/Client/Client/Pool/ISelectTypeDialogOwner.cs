using YPool.Client.Toolkit;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>What <see cref="SelectTypeDialog"/> calls on its table.</summary>
public interface ISelectTypeDialogOwner
{
    /// <summary>The applet; only its strings are looked up.</summary>
    IStringLookup GetApplet();

    /// <summary>The chooser's group, from the chooser's point of view.</summary>
    void SelectMyGroup(BallGroup group);
}
