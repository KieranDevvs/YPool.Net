using YPool.Client.Awt;

namespace YPool.Client.Toolkit;

/// <summary>The AWT container the canvas sits in (a frame or the applet): gets events nothing in the tree handled.</summary>
public interface IEventOwner
{
    /// <summary>Java <c>Component.handleEvent</c>.</summary>
    bool HandleEvent(JEvent uiEvent);
}
