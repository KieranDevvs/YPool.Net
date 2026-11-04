using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooComboBox</c>: a drop-down list. A read-only text box shows the chosen item; pressing the
/// arrow button opens a <see cref="ComboDropDown"/> under the box (moved up if it doesn't fit in the container),
/// at most 14 items tall with a scroll bar beyond that. Releasing on an item (after dragging from the button, or
/// clicking it in the open list) picks it and fires an <see cref="ActionEvent"/> with the item text.
/// </summary>
public class YahooComboBox : YahooControl
{
    /// <summary>Java <c>ycc_a</c>.</summary>
    public List<string> Items = [];

    /// <summary>Java <c>ycc_b</c>: the item last picked from the list (0 once the first item is added); <see cref="Select"/> doesn't update it.</summary>
    public int PickedIndex = -1;

    /// <summary>Java <c>ycc_c</c>: the current item (<see cref="GetItemIndex"/>).</summary>
    public int ItemIndex;

    /// <summary>Java <c>ycc_d</c>: the highlighted item in the open list, or -1.</summary>
    public int HighlightIndex = -1;

    /// <summary>Java <c>ycc_e</c>: the first item shown in the list (its scroll position).</summary>
    public int TopIndex;

    /// <summary>Java <c>e</c>: shows the current item (disabled, so it draws no frame).</summary>
    public YahooTextBox TextBox;

    /// <summary>Java <c>ycc_f</c>.</summary>
    public ComboArrowButton ArrowButton;

    /// <summary>Java <c>ycc_g</c>: the default font's metrics (Java set them when realised).</summary>
    private FontMetrics? _itemMetrics;

    /// <summary>Java <c>h</c>: the open list, or null.</summary>
    public ComboDropDown? DropDown;

    /// <summary>Java <c>i</c>: disabled (the arrow is grey and doesn't open the list).</summary>
    public bool Disabled;

    /// <summary>Java <c>j</c>: the arrow button is held down.</summary>
    public bool ArrowPressed;

    /// <summary>Java <c>k</c>: how far the list was moved up to fit in the container.</summary>
    public int DropDownShift;

    /// <summary>Java <c>m</c>: the 1-pixel dark line between the text and the arrow.</summary>
    public YahooComponent Separator;

    /// <summary>Java <c>ycc_n</c>: the row holding the text box, the separator and the arrow.</summary>
    public YahooControl Inner;

    public YahooComboBox(TimerEngine timers)
    {
        TextBox = new YahooTextBox(timers);
        ArrowButton = new ComboArrowButton(this);
        Separator = new YahooComponent(1, 1);
        Inner = new YahooControl();
        Add(Inner, 10, 1, 1, 1, 1, 0, 0, 2, 2, 2, 2);
        Inner.Add(TextBox, 17, 2, 2, 1, 1, 0, 0);
        TextBox.SetEnabled(false);
        Inner.Add(Separator, 10, 3, 3, 1, 1, 1, 0);
        Inner.Add(ArrowButton, 17, 0, 0, 1, 1, 2, 0);
    }

    /// <summary>Java <c>ycc_g</c>, also available before the combo is realised.</summary>
    public FontMetrics ItemMetrics => _itemMetrics ??= GetFontMetrics(DefaultFont);

    /// <summary>Java <c>_n</c>: closes the list.</summary>
    public void CloseDropDown()
    {
        GetContainer()!.Remove(DropDown!);
        DropDown = null;
    }

    public int GetPopupItemHeight() => ItemMetrics.Height;

    public int GetPopupVisibleCount()
    {
        var visibleCount = 14;

        if (Items.Count < visibleCount)
        {
            visibleCount = Items.Count;
        }

        if (visibleCount < 1)
        {
            visibleCount = 1;
        }

        return visibleCount;
    }

    public bool HasPopupScrollBar() => Items.Count > GetPopupVisibleCount();

    public int GetPopupListWidth() => GetPreferredWidth() + (HasPopupScrollBar() ? 12 : 0);

    public int GetPopupHeight() => GetPopupItemHeight() * GetPopupVisibleCount();

    /// <summary>Java <c>an</c>: creates the list (a subclass could supply another).</summary>
    protected virtual void CreateDropDown(int width, int height) => DropDown = new ComboDropDown(this, width, height);

    /// <summary>Java <c>cn</c>.</summary>
    public int GetItemCount() => Items.Count;

    public override bool OnMouseDown(MouseEvent e)
    {
        if (e.Target == ArrowButton && !Disabled)
        {
            HighlightIndex = -1;
            ArrowPressed = true;
            ArrowButton.Invalidate();

            if (DropDown is null)
            {
                var container = GetContainer()!;
                var width = GetPopupListWidth();
                var height = GetPopupHeight();
                var left = GetWorldLeft(container);
                var defaultTop = GetWorldTop(container) + GetPreferredHeight();
                var top = defaultTop;

                if (top + height > container.GetHeight())
                {
                    top = container.GetHeight() - height;
                }

                if (top < 0)
                {
                    top = 0;
                }

                DropDownShift = defaultTop - top;

                if (ItemIndex < TopIndex)
                {
                    TopIndex = ItemIndex;
                }

                if (ItemIndex >= TopIndex + GetPopupVisibleCount())
                {
                    TopIndex = ItemIndex - GetPopupVisibleCount() + 1;
                }

                CreateDropDown(width, height);
                container.Add(DropDown!, left, top, true);
                SetFocus(DropDown!, true);
            }
            else
            {
                CloseDropDown();
            }
        }

        return true;
    }

    /// <summary>Dragging from the arrow down into the list highlights the item under the pointer.</summary>
    public override bool OnMouseDrag(MouseEvent e)
    {
        var y = e.Y;

        if (DropDown is not null)
        {
            // Java ignores TopIndex here (a scrolled list highlights the wrong item while dragging).
            y -= GetPreferredHeight() + 2 - DropDownShift;
            HighlightIndex = -1;

            if (y >= 0)
            {
                var itemIndex = y / ItemMetrics.Height;

                if (itemIndex < Items.Count)
                {
                    HighlightIndex = itemIndex;
                }
            }

            DropDown.Invalidate();
        }

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        UiEvent? action = null;

        if (e.Target == ArrowButton)
        {
            ArrowPressed = false;
            ArrowButton.Invalidate();
            action = PickHighlighted();
        }

        if (action is not null)
        {
            DoEvent(action);
        }

        return true;
    }

    /// <summary>Java <c>fn</c>: makes item <paramref name="index"/> current (no event).</summary>
    public void Select(int index)
    {
        TextBox.SetText(Items[index]);
        ItemIndex = index;

        if (ItemIndex < TopIndex)
        {
            TopIndex = ItemIndex;
        }

        if (ItemIndex >= TopIndex + GetPopupVisibleCount())
        {
            TopIndex = ItemIndex - GetPopupVisibleCount() + 1;
        }
    }

    public int GetItemIndex() => ItemIndex;

    public override int GetPreferredWidth()
    {
        var maxWidth = 0;

        for (var i = 0; i < Items.Count; i++)
        {
            var itemWidth = ItemMetrics.StringWidth(Items[i]);

            if (itemWidth > maxWidth)
            {
                maxWidth = itemWidth;
            }
        }

        return maxWidth + base.GetPreferredWidth();
    }

    public override void Paint(YahooGraphics g)
    {
        TextBox.BackColor = GetFaceColor();
        base.Paint(g);
        g.DrawRoundedFrame(0, 0, GetWidth(), GetHeight(), GetLightColor(), GetDarkColor());
    }

    public override void Attach()
    {
        base.Attach();
        _itemMetrics = GetFontMetrics(DefaultFont);
        Separator.SetBackColor(GetDarkColor());
    }

    public void SetEnabled(bool enabled)
    {
        Disabled = !enabled;
        ArrowButton.Invalidate();
    }

    /// <summary>Java <c>setText</c>: adds an item (the first one added becomes current).</summary>
    public void AddItem(string item)
    {
        Items.Add(item);

        if (PickedIndex == -1)
        {
            PickedIndex = 0;
            TextBox.SetText(item);
        }

        DropDown?.Invalidate();
    }

    /// <summary>Java <c>Zm</c>: if the list is open with an item highlighted, picks it, closes the list and returns the action event.</summary>
    public ActionEvent? PickHighlighted()
    {
        if (DropDown is not null && HighlightIndex != -1)
        {
            CloseDropDown();
            PickedIndex = HighlightIndex;
            var item = Items[HighlightIndex];
            TextBox.SetText(item);
            ItemIndex = HighlightIndex;

            return new ActionEvent(this, item);
        }

        return null;
    }
}
