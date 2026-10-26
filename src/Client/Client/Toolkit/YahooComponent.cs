using YPool.Client.Awt;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooComponent</c>: the base of the applet's toolkit. A lightweight rectangle in its parent's
/// coordinates with grid-layout constraints, inherited colours, a dirty flag for incremental painting, and
/// Java 1.0 event handlers that return true when they consumed the event (otherwise it bubbles to the parent with
/// coordinates offset by this component's position).
/// </summary>
public class YahooComponent
{
    /// <summary><c>new Color(128)</c> (navy).</summary>
    public static readonly JColor DefaultColor = new(128);

    /// <summary>Dialog, plain, 13.</summary>
    public static readonly JFont DefaultFont = new(JFont.FontList[0], JFont.Plain, 13);

    /// <summary>Java <c>a</c>: paints no background of its own (see <see cref="PaintBackground"/>).</summary>
    public bool Transparent;

    /// <summary>Java <c>invalidated</c>: in a realised tree (between <see cref="Attach"/> and <see cref="Detach"/>).</summary>
    public bool Attached;

    /// <summary>Java <c>c</c>: ignored by hit testing.</summary>
    public bool HitTestDisabled;

    /// <summary>Java <c>d</c>: gets the focus when TAB is pressed here.</summary>
    public YahooComponent? TabTarget;

    public YahooControl? Parent;

    public int Left;
    public int Top;
    public int Width;
    public int Height;

    /// <summary>Java <c>n</c>: alignment in the grid cell: 10 centre; 11 top, 12 top-right, 13 right,
    /// 14 bottom-right, 15 bottom, 16 bottom-left, 17 left, 18 top-left.</summary>
    public int Align;

    /// <summary>Java <c>o</c>: stretch in the cell: 0 none, 1 both, 2 horizontally, 3 vertically.</summary>
    public int Fill;

    public int ColumnSpan;

    /// <summary>Java <c>rowCount</c>: rows spanned; for absolutely placed children it is also the z-order.</summary>
    public int RowSpan;

    public int Column;
    public int Row;

    public int MarginTop;
    public int MarginLeft;
    public int MarginBottom;
    public int MarginRight;

    /// <summary>Java <c>x</c>: takes spare space: 1 both ways, 2 horizontally, 3 vertically.</summary>
    public int Grow;

    /// <summary>Java <c>useAbsoluteCoords</c>: placed at (MarginLeft, MarginTop) outside the grid, above it.</summary>
    public bool Absolute;

    /// <summary>Java <c>z</c>: needs painting.</summary>
    public bool Dirty = true;

    /// <summary>Java <c>A</c>: painting enabled.</summary>
    public bool PaintEnabled = true;

    public JColor? ForeColor;
    public JColor? BackColor;

    /// <summary>Java <c>ante_bbbackground</c>: button face.</summary>
    public JColor? FaceColor;

    /// <summary>Java <c>ante_bbshadow</c>.</summary>
    public JColor? ShadowColor;

    /// <summary>Java <c>ante_bboutlinelight</c>.</summary>
    public JColor? LightColor;

    /// <summary>Java <c>ante_bboutlinedark</c>.</summary>
    public JColor? DarkColor;

    /// <summary>Java <c>H</c>: the layout is measured and valid.</summary>
    public bool LayoutValid;

    /// <summary>Java <c>visible</c>: painting is clipped to the bounds.</summary>
    public bool Clipped;

    /// <summary>Java <c>J</c>: an overlay, painted in the overlay pass (on top, every frame) rather than incrementally.</summary>
    public bool Overlay;

    /// <summary>Java <c>width1</c> / <c>height1</c>: the preferred size (0: computed by the layout).</summary>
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

    /// <summary>Java <c>Bn</c>.</summary>
    internal int OuterHeight() => GetPreferredHeight() + MarginTop + MarginBottom;

    /// <summary>Java <c>Cn</c>.</summary>
    internal int OuterWidth() => GetPreferredWidth() + MarginLeft + MarginRight;

    /// <summary>Java <c>componentAtPos</c>: the deepest component at (x, y) in this component's coordinates.</summary>
    public virtual YahooComponent ComponentAt(int x, int y) => this;

    public virtual bool Contains(int x, int y) => x >= Left && x < Left + Width && y >= Top && y < Top + Height;

    /// <summary>Java <c>containsLine</c>: intersects the rectangle (x1, y1)–(x2, y2).</summary>
    internal bool Intersects(int x1, int y1, int x2, int y2) =>
        x1 < Left + Width && y1 < Top + Height && x2 >= Left && y2 >= Top;

    /// <summary>Java <c>Dn</c>: needs painting (a control marks its whole subtree).</summary>
    public virtual void MarkDirty() => Dirty = true;

    /// <summary>Java <c>doEvent</c>: handles the event here or bubbles it to the parent.</summary>
    public void DoEvent(JEvent uiEvent)
    {
        var tab = TabTarget;

        if (uiEvent.Id == JEvent.KeyPress && uiEvent.Key == JEvent.Tab && tab is not null)
        {
            tab.RequestFocus(true);
        }
        else if (!ProcessEvent(uiEvent))
        {
            uiEvent.X += Left;
            uiEvent.Y += Top;
            Parent?.DoEvent(uiEvent);
        }
    }

    /// <summary>Java <c>En</c>: removed from the realised tree.</summary>
    public virtual void Detach() => Attached = false;

    public virtual bool OnActionEvent(JEvent uiEvent, object? argument) => false;

    public virtual bool OnKeyPress(JEvent uiEvent, int key) => false;

    public virtual bool OnKeyRelease(JEvent uiEvent, int key) => false;

    public virtual bool OnMouseDown(JEvent uiEvent, int x, int y) => false;

    public virtual bool OnMouseDrag(JEvent uiEvent, int x, int y) => false;

    public virtual bool OnMouseEnter(JEvent uiEvent, int x, int y) => false;

    public virtual bool OnMouseExit(JEvent uiEvent, int x, int y) => false;

    public virtual bool OnMouseMove(JEvent uiEvent, int x, int y) => false;

    public virtual bool OnMouseUp(JEvent uiEvent, int x, int y) => false;

    /// <summary>Java <c>wn</c>: something dragged with <see cref="StartDrag"/> was dropped here.</summary>
    public virtual bool OnDragDrop(JEvent uiEvent, int x, int y) => false;

    public virtual JColor? GetBackColor() => BackColor ?? Parent?.GetBackColor();

    public virtual YahooControl? GetContainer() => Parent?.GetContainer();

    public virtual JFontMetrics GetFontMetrics(JFont font) => JFontMetrics.For(font);

    public virtual JColor? GetForeColor() => ForeColor ?? Parent?.GetForeColor();

    public int GetHeight() => Height;

    public int GetWidth() => Width;

    public virtual int GetPreferredHeight() => PreferredHeight;

    public virtual int GetPreferredWidth() => PreferredWidth;

    public YahooControl? GetParent() => Parent;

    /// <summary>
    /// Java <c>getParentBackColor</c>: the component that paints the background behind this one: null if this one
    /// has a background colour, otherwise the nearest ancestor's background component.
    /// </summary>
    public virtual YahooComponent? GetBackgroundProvider() => BackColor is null ? Parent?.GetBackgroundProvider() : null;

    /// <summary>X of this component relative to the ancestor <paramref name="ancestor"/>.</summary>
    public int GetWorldLeft(YahooComponent? ancestor) => ancestor == this ? 0 : Left + Parent!.GetWorldLeft(ancestor);

    public int GetWorldTop(YahooComponent? ancestor) => ancestor == this ? 0 : Top + Parent!.GetWorldTop(ancestor);

    /// <summary>Java <c>Gn</c>: take the keyboard focus.</summary>
    public void RequestFocus(bool focusLostOnClickElsewhere) => SetFocus(this, focusLostOnClickElsewhere);

    /// <summary>Java <c>Hn</c>.</summary>
    public void SetOverlay(bool overlay) => Overlay = overlay;

    /// <summary>Java <c>in</c>.</summary>
    public JColor? GetFaceColor() => FaceColor ?? Parent?.GetFaceColor();

    /// <summary>Java <c>jn</c>.</summary>
    public JColor? GetDarkColor() => DarkColor ?? Parent?.GetDarkColor();

    /// <summary>Java <c>kn</c>.</summary>
    public JColor? GetLightColor() => LightColor ?? Parent?.GetLightColor();

    /// <summary>Java <c>ln</c>.</summary>
    public JColor? GetShadowColor() => ShadowColor ?? Parent?.GetShadowColor();

    /// <summary>Java <c>invalidate</c>: repaint this component (if it is attached).</summary>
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

    /// <summary>Java <c>m</c>: lays out children after a size change.</summary>
    public virtual void Layout()
    {
    }

    /// <summary>Java <c>nc</c>.</summary>
    public void SetColors(JColor? fore, JColor? back, JColor? face, JColor? dark, JColor? light, JColor? shadow)
    {
        ForeColor = fore;
        BackColor = back;
        FaceColor = face;
        ShadowColor = shadow;
        LightColor = light;
        DarkColor = dark;
        Invalidate();
    }

    /// <summary>Java <c>notifyRemoveComponent</c>: an area (in this component's coordinates) must be repainted.</summary>
    internal virtual void AddDirtyArea(int x, int y, int width, int height) =>
        Parent?.AddDirtyArea(x + Left, y + Top, width, height);

    public virtual void Paint(YahooGraphics graphics) => PaintBackground(graphics);

    /// <summary>Java <c>paint(g, l, t, r, b)</c>: paints for a child that needs this background behind it.</summary>
    public virtual void PaintArea(YahooGraphics graphics, int left, int top, int right, int bottom) => Paint(graphics);

    /// <summary>
    /// Java <c>paintTo</c>: the background. Fills with the background colour, or, if a background component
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

        var x = GetWorldLeft(provider.GetParent());
        var y = GetWorldTop(provider.GetParent());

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

    /// <summary>Java <c>processEvent</c>: dispatches to the On… handlers.</summary>
    public virtual bool ProcessEvent(JEvent uiEvent) => uiEvent.Id switch
    {
        JEvent.MouseDown => OnMouseDown(uiEvent, uiEvent.X, uiEvent.Y),
        JEvent.MouseUp => OnMouseUp(uiEvent, uiEvent.X, uiEvent.Y),
        JEvent.MouseDrag => OnMouseDrag(uiEvent, uiEvent.X, uiEvent.Y),
        JEvent.MouseMove => OnMouseMove(uiEvent, uiEvent.X, uiEvent.Y),
        JEvent.MouseEnter => OnMouseEnter(uiEvent, uiEvent.X, uiEvent.Y),
        JEvent.MouseExit => OnMouseExit(uiEvent, uiEvent.X, uiEvent.Y),
        JEvent.ActionEvent => OnActionEvent(uiEvent, uiEvent.Argument),
        JEvent.DragDrop => OnDragDrop(uiEvent, uiEvent.X, uiEvent.Y),
        JEvent.KeyPress or JEvent.KeyAction => OnKeyPress(uiEvent, uiEvent.Key),
        JEvent.KeyRelease or JEvent.KeyActionRelease => OnKeyRelease(uiEvent, uiEvent.Key),
        _ => false,
    };

    /// <summary>Java <c>Qn</c>.</summary>
    public void SetPaintEnabled(bool enabled)
    {
        PaintEnabled = enabled;

        if (enabled && Dirty)
        {
            Invalidate();
        }
    }

    /// <summary>Java <c>rb</c>: the layout must be measured again.</summary>
    public virtual void InvalidateLayout()
    {
        LayoutValid = false;
        Parent?.InvalidateLayout();
        Invalidate();
    }

    /// <summary>Java <c>realingChilds</c>: added to a realised tree.</summary>
    public virtual void Attach() => Attached = true;

    public void SetBackColor(JColor? color)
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

    /// <summary>Java <c>setCoords</c>: moves the component.</summary>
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

    public void SetForeColor(JColor? color)
    {
        ForeColor = color;
        Invalidate();
    }

    /// <summary>Java <c>Sn</c>.</summary>
    public void SetTransparent(bool transparent) => Transparent = transparent;

    /// <summary>Java <c>Tn</c>: the z-order of an absolutely placed component.</summary>
    public void SetZOrder(int z) => SetZOrder(z, true);

    /// <summary>Java <c>Un</c>.</summary>
    public void SetZOrder(int z, bool resort)
    {
        RowSpan = z;

        if (Parent is not null && resort)
        {
            Parent.SortByZOrder();
        }
    }

    /// <summary>Java <c>vb</c>: this component (and its ancestors) need painting.</summary>
    public virtual void RequestRepaint()
    {
        Dirty = true;
        Parent?.RequestRepaint();
    }

    /// <summary>Java <c>Vg</c>: starts dragging <paramref name="image"/> from this component.</summary>
    public void StartDrag(YahooComponent image, JEvent uiEvent, int x, int y) => GetContainer()!.BeginDrag(this, image, uiEvent, x, y);

    /// <summary>Java <c>wb</c>: the container should repaint soon.</summary>
    public virtual void RequestUpdate() => Parent?.RequestUpdate();

    /// <summary>Java <c>xb</c>: gives <paramref name="component"/> the keyboard focus.</summary>
    public virtual void SetFocus(YahooComponent component, bool focusLostOnClickElsewhere) =>
        Parent?.SetFocus(component, focusLostOnClickElsewhere);

    /// <summary>Java <c>zn</c>: the overlay pass over the area (left, top)–(right, bottom).</summary>
    protected internal virtual void PaintOverlays(YahooGraphics graphics, int left, int top, int right, int bottom)
    {
        if (Overlay)
        {
            MarkDirty();
            Paint(graphics);
        }
    }
}
