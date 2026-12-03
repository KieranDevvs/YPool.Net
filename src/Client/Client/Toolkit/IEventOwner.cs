using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>The native container the canvas sits in (a frame or the applet): gets events nothing in the tree handled.</summary>
public interface IEventOwner
{
    /// <summary>An event nothing in the tree handled; true if the owner did.</summary>
    bool HandleEvent(UiEvent uiEvent);
}
