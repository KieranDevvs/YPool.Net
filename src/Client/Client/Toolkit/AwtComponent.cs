using YPool.Client.Awt;

namespace YPool.Client.Toolkit;

/// <summary>
/// A heavyweight AWT 1.0 component as the client used them (the applet and its frames): <see cref="HandleEvent"/>
/// dispatches to the old-style handlers, which subclasses override.
/// </summary>
public abstract class AwtComponent : IEventOwner
{
    /// <summary>Java <c>Component.handleEvent</c>.</summary>
    public virtual bool HandleEvent(JEvent e) => e.Id switch
    {
        JEvent.MouseEnter => MouseEnter(e, e.X, e.Y),
        JEvent.MouseExit => MouseExit(e, e.X, e.Y),
        JEvent.MouseMove => MouseMove(e, e.X, e.Y),
        JEvent.MouseDown => MouseDown(e, e.X, e.Y),
        JEvent.MouseDrag => MouseDrag(e, e.X, e.Y),
        JEvent.MouseUp => MouseUp(e, e.X, e.Y),
        JEvent.KeyPress or JEvent.KeyAction => KeyDown(e, e.Key),
        JEvent.KeyRelease or JEvent.KeyActionRelease => KeyUp(e, e.Key),
        JEvent.ActionEvent => Action(e, e.Argument),
        JEvent.GotFocus => GotFocus(e, e.Argument),
        JEvent.LostFocus => LostFocus(e, e.Argument),
        _ => false,
    };

    public virtual bool MouseEnter(JEvent uiEvent, int x, int y) => false;

    public virtual bool MouseExit(JEvent uiEvent, int x, int y) => false;

    public virtual bool MouseMove(JEvent uiEvent, int x, int y) => false;

    public virtual bool MouseDown(JEvent uiEvent, int x, int y) => false;

    public virtual bool MouseDrag(JEvent uiEvent, int x, int y) => false;

    public virtual bool MouseUp(JEvent uiEvent, int x, int y) => false;

    public virtual bool KeyDown(JEvent uiEvent, int key) => false;

    public virtual bool KeyUp(JEvent uiEvent, int key) => false;

    /// <summary>Java <c>action(Event, Object)</c>: a button or other control fired.</summary>
    public virtual bool Action(JEvent uiEvent, object? argument) => false;

    public virtual bool GotFocus(JEvent uiEvent, object? argument) => false;

    public virtual bool LostFocus(JEvent uiEvent, object? argument) => false;
}
