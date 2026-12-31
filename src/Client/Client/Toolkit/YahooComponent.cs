using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// The base of the applet's toolkit. A lightweight rectangle in its parent's
/// coordinates with grid-layout constraints, inherited colours, a dirty flag for incremental painting, and
/// event handlers that return true when they consumed the event (otherwise it bubbles to the parent with
/// coordinates offset by this component's position).
/// </summary>
public class YahooComponent
{
    /// <summary><c>new Color(128)</c> (navy).</summary>
    public static readonly RgbColor DefaultColor = new(128);

    /// <summary>Dialog, plain, 13.</summary>
    public static readonly Font DefaultFont = new(Font.FontList[0], FontStyle.Plain, 13);

    /// <summary>Paints no background of its own (see <see cref="PaintBackground"/>).</summary>
    public bool Transparent;

    /// <summary>In a realised tree (between <see cref="Attach"/> and <see cref="Detach"/>).</summary>
    public bool Attached;

    /// <summary>Ignored by hit testing.</summary>
    public bool HitTestDisabled;

    /// <summary>Gets the focus when TAB is pressed here.</summary>
    public YahooComponent? TabTarget;

    public YahooControl? Parent;

    public int Left;
    public int Top;
    public int Width;
    public int Height;

    /// <summary>Alignment in the grid cell: 10 centre; 11 top, 12 top-right, 13 right,
    /// 14 bottom-right, 15 bottom, 16 bottom-left, 17 left, 18 top-left.</summary>
    public int Align;

    /// <summary>Stretch in the cell: 0 none, 1 both, 2 horizontally, 3 vertically.</summary>
    public int Fill;

    public int ColumnSpan;

    /// <summary>Rows spanned; for absolutely placed children it is also the z-order.</summary>
    public int RowSpan;

    public int Column;
    public int Row;

    public int MarginTop;
    public int MarginLeft;
    public int MarginBottom;
    public int MarginRight;

    /// <summary>Takes spare space: 1 both ways, 2 horizontally, 3 vertically.</summary>
    public int Grow;

    /// <summary>Placed at (MarginLeft, MarginTop) outside the grid, above it.</summary>
    public bool Absolute;

    /// <summary>Needs painting.</summary>
    public bool Dirty = true;

    /// <summary>Painting enabled.</summary>
    public bool PaintEnabled = true;

    public RgbColor? ForeColor;
    public RgbColor? BackColor;

    /// <summary>The button face colour.</summary>
    public RgbColor? FaceColor;

    public RgbColor? ShadowColor;

    public RgbColor? LightColor;

    public RgbColor? DarkColor;

    /// <summary>The layout is measured and valid.</summary>
    public bool LayoutValid;

    /// <summary>Painting is clipped to the bounds.</summary>
    public bool Clipped;

    /// <summary>An overlay, painted in the overlay pass (on top, every frame) rather than incrementally.</summary>
    public bool Overlay;

    /// <summary>The preferred size (0: computed by the layout).</summary>
    protected int PreferredWidth;
    protected int PreferredHeight;

    public YahooComponent()
        : this(false)
    {
    }

    public YahooComponent(bool clipped)
        : this(clipped, 0, 0)
    {
    }

    public YahooComponent(bool clipped, int width, int height)
    {
        Clipped = clipped;
        PreferredWidth = width;
        PreferredHeight = height;
    }

    public YahooComponent(int width, int height)
        : this(false, width, height)
    {
    }

    internal int OuterHeight() => GetPreferredHeight() + MarginTop + MarginBottom;

    internal int OuterWidth() => GetPreferredWidth() + MarginLeft + MarginRight;

    /// <summary>The deepest component at (x, y) in this component's coordinates.</summary>
    public virtual YahooComponent ComponentAt(int x, int y) => this;

    public virtual bool Contains(int x, int y) => x >= Left && x < Left + Width && y >= Top && y < Top + Height;

    /// <summary>Intersects the rectangle (x1, y1)–(x2, y2).</summary>
    internal bool Intersects(int x1, int y1, int x2, int y2) =>
        x1 < Left + Width && y1 < Top + Height && x2 >= Left && y2 >= Top;

    /// <summary>Needs painting (a control marks its whole subtree).</summary>
    public virtual void MarkDirty() => Dirty = true;

    /// <summary>
    /// Handles the event here, or passes it up to the parent, in the parent's coordinates. A Tab typed here moves the
    /// focus to <see cref="TabTarget"/> instead.
    /// </summary>
    public void DoEvent(UiEvent uiEvent)
    {
        var tab = TabTarget;

        if (uiEvent is KeyEvent { Kind: KeyEventKind.Press, Key: KeyCode.Tab } && tab is not null)
        {
            tab.RequestFocus(true);
        }
        else if (!ProcessEvent(uiEvent))
        {
            uiEvent.Offset(Left, Top);
            Parent?.DoEvent(uiEvent);
        }
    }

    /// <summary>Removed from the realised tree.</summary>
    public virtual void Detach() => Attached = false;

    public virtual bool OnActionEvent(ActionEvent uiEvent) => false;

    public virtual bool OnKeyPress(KeyEvent uiEvent) => false;

    public virtual bool OnKeyRelease(KeyEvent uiEvent) => false;

    public virtual bool OnMouseDown(MouseEvent uiEvent) => false;

    public virtual bool OnMouseDrag(MouseEvent uiEvent) => false;

    public virtual bool OnMouseEnter(MouseEvent uiEvent) => false;

    public virtual bool OnMouseExit(MouseEvent uiEvent) => false;

    public virtual bool OnMouseMove(MouseEvent uiEvent) => false;

    public virtual bool OnMouseUp(MouseEvent uiEvent) => false;

    /// <summary>
    /// The press on this component was taken away (<see cref="MouseEventKind.TakenAway"/>). Unless the component does something else
    /// then, it comes up far away from it, so nothing comes of the press.
    /// </summary>
    public virtual bool OnMouseTakenAway(MouseEvent uiEvent) =>
        OnMouseUp(new MouseEvent(this, uiEvent.Timestamp, MouseEventKind.Up, FarAway, FarAway, uiEvent.Modifiers) { Hand = uiEvent.Hand, IsTouch = uiEvent.IsTouch });

    private const int FarAway = -100_000;

    /// <summary>The whole of a text that is cut off at (x, y), or null where none is.</summary>
    public virtual string? WholeTextAt(int x, int y) => null;

    /// <summary>Whether this component keeps the keyboard when <paramref name="pressed"/> is clicked.</summary>
    public virtual bool KeepsFocus(YahooComponent pressed) => pressed == this;

    /// <summary>Something dragged with <see cref="StartDrag"/> was dropped here.</summary>
    public virtual bool OnDragDrop(DragDropEvent uiEvent) => false;

    public virtual RgbColor? GetBackColor() => BackColor ?? Parent?.GetBackColor();

    public virtual YahooControl? GetContainer() => Parent?.GetContainer();

    public virtual FontMetrics GetFontMetrics(Font font) => FontMetrics.For(font);

    public virtual RgbColor? GetForeColor() => ForeColor ?? Parent?.GetForeColor();

    public virtual int GetPreferredHeight() => PreferredHeight;

    public virtual int GetPreferredWidth() => PreferredWidth;

    /// <summary>
    /// The component that paints the background behind this one: null if this one
    /// has a background colour, otherwise the nearest ancestor's background component.
    /// </summary>
    public virtual YahooComponent? GetBackgroundProvider() => BackColor is null ? Parent?.GetBackgroundProvider() : null;

    /// <summary>X of this component relative to the ancestor <paramref name="ancestor"/>.</summary>
    public int GetWorldLeft(YahooComponent? ancestor) => ancestor == this ? 0 : Left + Parent!.GetWorldLeft(ancestor);

    public int GetWorldTop(YahooComponent? ancestor) => ancestor == this ? 0 : Top + Parent!.GetWorldTop(ancestor);

    /// <summary>Take the keyboard focus.</summary>
    public void RequestFocus(bool focusLostOnClickElsewhere) => SetFocus(this, focusLostOnClickElsewhere);

    public void SetOverlay(bool overlay) => Overlay = overlay;

    public RgbColor? GetFaceColor() => FaceColor ?? Parent?.GetFaceColor();

    public RgbColor? GetDarkColor() => DarkColor ?? Parent?.GetDarkColor();

    public RgbColor? GetLightColor() => LightColor ?? Parent?.GetLightColor();

    public RgbColor? GetShadowColor() => ShadowColor ?? Parent?.GetShadowColor();

    /// <summary>Repaint this component (if it is attached).</summary>
    public virtual void Invalidate()
    {
        if (!Attached)
        {
            return;
        }

        AddDirtyArea(0, 0, Width, Height);

        if (!Overlay)
        {
            RequestRepaint();
        }
    }

    /// <summary>Lays out children after a size change.</summary>
    public virtual void Layout()
    {
    }

    public void SetColors(RgbColor? fore, RgbColor? back, RgbColor? face, RgbColor? dark, RgbColor? light, RgbColor? shadow)
    {
        ForeColor = fore;
        BackColor = back;
        FaceColor = face;
        ShadowColor = shadow;
        LightColor = light;
        DarkColor = dark;
        Invalidate();
    }

    /// <summary>An area (in this component's coordinates) must be repainted.</summary>
    internal virtual void AddDirtyArea(int x, int y, int width, int height) =>
        Parent?.AddDirtyArea(x + Left, y + Top, width, height);

    public virtual void Paint(YahooGraphics graphics) => PaintBackground(graphics);

    /// <summary>Paints for a child that needs this background behind it.</summary>
    public virtual void PaintArea(YahooGraphics graphics, int left, int top, int right, int bottom) => Paint(graphics);

    /// <summary>
    /// The background. Fills with the background colour, or, if a background component
    /// provides it (an image, say), has that component paint the area this one covers.
    /// </summary>
    public void PaintBackground(YahooGraphics graphics)
    {
        if (Transparent)
        {
            return;
        }

        var provider = GetBackgroundProvider();

        if (provider == this || provider is null)
        {
            graphics.SetColor(GetBackColor());
            graphics.FillRectangle(0, 0, Width, Height);

            return;
        }

        var x = GetWorldLeft(provider.Parent);
        var y = GetWorldTop(provider.Parent);

        if (provider.Clipped && !Clipped)
        {
            var providerGraphics = graphics.Create(0, 0, Width, Height);
            providerGraphics.Left = -x;
            providerGraphics.Top = -y;
            provider.PaintArea(providerGraphics, x, y, Width, Height);
        }
        else
        {
            graphics.Left -= x;
            graphics.Top -= y;
            provider.PaintArea(graphics, x, y, Width, Height);
            graphics.Left += x;
            graphics.Top += y;
        }
    }

    /// <summary>Dispatches to the On… handlers; true when one handled it (the event then goes no further).</summary>
    public virtual bool ProcessEvent(UiEvent uiEvent) => uiEvent switch
    {
        MouseEvent mouse => mouse.Kind switch
        {
            MouseEventKind.Down => OnMouseDown(mouse),
            MouseEventKind.Up => OnMouseUp(mouse),
            MouseEventKind.Drag => OnMouseDrag(mouse),
            MouseEventKind.Move => OnMouseMove(mouse),
            MouseEventKind.Enter => OnMouseEnter(mouse),
            MouseEventKind.Exit => OnMouseExit(mouse),
            MouseEventKind.TakenAway => OnMouseTakenAway(mouse),
            _ => false,
        },
        ActionEvent action => OnActionEvent(action),
        DragDropEvent drop => OnDragDrop(drop),
        KeyEvent key => key.IsPress ? OnKeyPress(key) : OnKeyRelease(key),
        _ => false,
    };

    public void SetPaintEnabled(bool enabled)
    {
        PaintEnabled = enabled;

        if (enabled && Dirty)
        {
            Invalidate();
        }
    }

    /// <summary>The layout must be measured again.</summary>
    public virtual void InvalidateLayout()
    {
        LayoutValid = false;
        Parent?.InvalidateLayout();
        Invalidate();
    }

    /// <summary>Added to a realised tree.</summary>
    public virtual void Attach() => Attached = true;

    public void SetBackColor(RgbColor? color)
    {
        BackColor = color;
        Invalidate();
    }

    public void SetBounds(int left, int top, int width, int height)
    {
        AddDirtyArea(0, 0, width, height);
        Left = left;
        Top = top;
        Width = PreferredWidth = width;
        Height = PreferredHeight = height;

        if (LayoutValid)
        {
            Layout();
            Invalidate();
        }
    }

    /// <summary>Moves the component.</summary>
    public void SetLocation(int left, int top) => SetLocation(left, top, true);

    public void SetLocation(int left, int top, bool erase)
    {
        if (erase)
        {
            AddDirtyArea(0, 0, Width, Height);
        }

        Left = left;
        Top = top;
        AddDirtyArea(0, 0, Width, Height);
    }

    public void SetForeColor(RgbColor? color)
    {
        ForeColor = color;
        Invalidate();
    }

    public void SetTransparent(bool transparent) => Transparent = transparent;

    /// <summary>The z-order of an absolutely placed component.</summary>
    public void SetZOrder(int z) => SetZOrder(z, true);

    public void SetZOrder(int z, bool resort)
    {
        RowSpan = z;

        if (Parent is not null && resort)
        {
            Parent.SortByZOrder();
        }
    }

    /// <summary>This component (and its ancestors) need painting.</summary>
    public virtual void RequestRepaint()
    {
        Dirty = true;
        Parent?.RequestRepaint();
    }

    /// <summary>Starts dragging <paramref name="image"/> from this component.</summary>
    public void StartDrag(YahooComponent image, MouseEvent uiEvent, int x, int y) => GetContainer()!.BeginDrag(this, image, uiEvent, x, y);

    /// <summary>The container should repaint soon.</summary>
    public virtual void RequestUpdate() => Parent?.RequestUpdate();

    /// <summary>Gives <paramref name="component"/> the keyboard focus.</summary>
    public virtual void SetFocus(YahooComponent component, bool focusLostOnClickElsewhere) =>
        Parent?.SetFocus(component, focusLostOnClickElsewhere);

    /// <summary>The overlay pass over the area (left, top)–(right, bottom).</summary>
    protected internal virtual void PaintOverlays(YahooGraphics graphics, int left, int top, int right, int bottom)
    {
        if (Overlay)
        {
            MarkDirty();
            Paint(graphics);
        }
    }
}
