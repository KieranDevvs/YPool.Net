namespace YPool.Client.Awt;

/// <summary>
/// <c>java.awt.Event</c>, the Java 1.0 event model the applet's toolkit is built on: one mutable object with an
/// id, a target, coordinates (adjusted as the event bubbles up through parents), a key and modifiers.
/// </summary>
public sealed class JEvent
{
    // Modifiers
    public const int ShiftMask = 1;
    public const int ControlMask = 2;
    public const int MetaMask = 4;
    public const int AltMask = 8;

    // Action keys (KEY_ACTION / KEY_ACTION_RELEASE)
    public const int Home = 1000;
    public const int End = 1001;
    public const int PgUp = 1002;
    public const int PgDn = 1003;
    public const int Up = 1004;
    public const int Down = 1005;
    public const int Left = 1006;
    public const int Right = 1007;
    public const int F1 = 1008;
    public const int F12 = 1019;
    public const int Insert = 1025;

    // Plain keys (KEY_PRESS)
    public const int Enter = '\n';
    public const int BackSpace = '\b';
    public const int Tab = '\t';
    public const int Escape = 27;
    public const int Delete = 127;

    // Event ids
    public const int WindowDestroy = 201;
    public const int WindowExpose = 202;
    public const int WindowIconify = 203;
    public const int WindowDeiconify = 204;
    public const int WindowMoved = 205;
    public const int KeyPress = 401;
    public const int KeyRelease = 402;
    public const int KeyAction = 403;
    public const int KeyActionRelease = 404;
    public const int MouseDown = 501;
    public const int MouseUp = 502;
    public const int MouseMove = 503;
    public const int MouseEnter = 504;
    public const int MouseExit = 505;
    public const int MouseDrag = 506;
    public const int ScrollLineUp = 601;
    public const int ScrollLineDown = 602;
    public const int ListSelect = 701;
    public const int ListDeselect = 702;
    public const int ActionEvent = 1001;
    public const int GotFocus = 1004;
    public const int LostFocus = 1005;

    /// <summary>The toolkit's private drag-and-drop event (<c>0x10000</c>).</summary>
    public const int DragDrop = 0x10000;

    public JEvent(object? target, long when, int id, int x, int y, int key, int modifiers, object? argument = null)
    {
        Target = target;
        When = when;
        Id = id;
        X = x;
        Y = y;
        Key = key;
        Modifiers = modifiers;
        Argument = argument;
    }

    /// <summary><c>new Event(target, id, arg)</c>.</summary>
    public JEvent(object? target, int id, object? argument)
        : this(target, 0, id, 0, 0, 0, 0, argument)
    {
    }

    public object? Target { get; set; }

    public long When { get; set; }

    public int Id { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public int Key { get; set; }

    public int Modifiers { get; set; }

    public int ClickCount { get; set; }

    public object? Argument { get; set; }

    public bool ShiftDown => (Modifiers & ShiftMask) != 0;

    public bool ControlDown => (Modifiers & ControlMask) != 0;

    public bool MetaDown => (Modifiers & MetaMask) != 0;

    public override string ToString() => $"Event[id={Id},x={X},y={Y},key={Key},mod={Modifiers},target={Target?.GetType().Name}]";
}
