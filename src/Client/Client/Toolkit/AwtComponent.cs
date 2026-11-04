using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// A heavyweight AWT 1.0 component as the client used them (the applet and its frames): <see cref="HandleEvent"/>
/// dispatches to the old-style handlers, which subclasses override.
/// </summary>
public abstract class AwtComponent : IEventOwner
{
    /// <summary>Dispatches an event nothing in the tree handled to the handlers below.</summary>
    public virtual bool HandleEvent(UiEvent uiEvent) => uiEvent switch
    {
        MouseEvent mouse => mouse.Kind switch
        {
            MouseEventKind.Enter => MouseEnter(mouse),
            MouseEventKind.Exit => MouseExit(mouse),
            MouseEventKind.Move => MouseMove(mouse),
            MouseEventKind.Down => MouseDown(mouse),
            MouseEventKind.Drag => MouseDrag(mouse),
            MouseEventKind.Up => MouseUp(mouse),
            _ => false,
        },
        KeyEvent key => key.IsPress ? KeyDown(key) : KeyUp(key),
        ActionEvent action => Action(action),
        FocusEvent { Gained: true } focus => GotFocus(focus),
        FocusEvent focus => LostFocus(focus),
        _ => false,
    };

    public virtual bool MouseEnter(MouseEvent uiEvent) => false;

    public virtual bool MouseExit(MouseEvent uiEvent) => false;

    public virtual bool MouseMove(MouseEvent uiEvent) => false;

    public virtual bool MouseDown(MouseEvent uiEvent) => false;

    public virtual bool MouseDrag(MouseEvent uiEvent) => false;

    public virtual bool MouseUp(MouseEvent uiEvent) => false;

    public virtual bool KeyDown(KeyEvent uiEvent) => false;

    public virtual bool KeyUp(KeyEvent uiEvent) => false;

    /// <summary>Java <c>action(Event, Object)</c>: a button or other control fired.</summary>
    public virtual bool Action(ActionEvent uiEvent) => false;

    public virtual bool GotFocus(FocusEvent uiEvent) => false;

    public virtual bool LostFocus(FocusEvent uiEvent) => false;
}
