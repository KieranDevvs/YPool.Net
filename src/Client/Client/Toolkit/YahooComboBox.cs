using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// A drop-down list. A read-only text box shows the chosen item; pressing the
/// arrow button opens a <see cref="ComboDropDown"/> under the box (moved up if it doesn't fit in the container),
/// at most 14 items tall with a scroll bar beyond that. Releasing on an item (after dragging from the button, or
/// clicking it in the open list) picks it and fires an <see cref="ActionEvent"/> with the item text.
/// </summary>
public class YahooComboBox : YahooControl
{
    public List<string> Items = [];

    /// <summary>The item last picked from the list (0 once the first item is added); <see cref="Select"/> doesn't update it.</summary>
    public int PickedIndex = -1;

    /// <summary>The current item (<see cref="ItemIndex"/>).</summary>
    public int ItemIndex;

    /// <summary>The highlighted item in the open list, or -1.</summary>
    public int HighlightIndex = -1;

    /// <summary>The first item shown in the list (its scroll position).</summary>
    public int TopIndex;

    /// <summary>Shows the current item (disabled, so it draws no frame).</summary>
    public YahooTextBox TextBox;

    public ComboArrowButton ArrowButton;

    /// <summary>The default font's metrics (the original set them when realised).</summary>
    private FontMetrics? _itemMetrics;

    /// <summary>The open list, or null.</summary>
    public ComboDropDown? DropDown;

    /// <summary>Disabled (the arrow is grey and doesn't open the list).</summary>
    public bool Disabled;

    /// <summary>The arrow button is held down.</summary>
    public bool ArrowPressed;

    /// <summary>How far the list was moved up to fit in the container.</summary>
    public int DropDownShift;

    /// <summary>The 1-pixel dark line between the text and the arrow.</summary>
    public YahooComponent Separator;

    /// <summary>The row holding the text box, the separator and the arrow.</summary>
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

    /// <summary>The default font's metrics, also available before the combo is realised.</summary>
    public FontMetrics ItemMetrics => _itemMetrics ??= GetFontMetrics(DefaultFont);

    /// <summary>Closes the list.</summary>
    public void CloseDropDown()
    {
        GetContainer()!.Remove(DropDown!);
        DropDown = null;
    }

    public int PopupItemHeight => ItemMetrics.Height;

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

    public int GetPopupHeight() => PopupItemHeight * GetPopupVisibleCount();

    /// <summary>Creates the list (a subclass could supply another).</summary>
    protected virtual void CreateDropDown(int width, int height) => DropDown = new ComboDropDown(this, width, height);

    public int ItemCount => Items.Count;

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

                if (top + height > container.Height)
                {
                    top = container.Height - height;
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
            // Kept from the original: TopIndex is ignored here (a scrolled list highlights the wrong item while dragging).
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

    /// <summary>Makes item <paramref name="index"/> current (no event).</summary>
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

    /// <summary>The player picks item <paramref name="index"/>, without opening the list.</summary>
    public void Pick(int index)
    {
        if (!Disabled && index >= 0 && index < Items.Count)
        {
            PickedIndex = index;
            Select(index);
            DoEvent(new ActionEvent(this, Items[index]));
        }
    }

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
        g.DrawRoundedFrame(0, 0, Width, Height, GetLightColor(), GetDarkColor());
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

    /// <summary>Adds an item (the first one added becomes current).</summary>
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

    /// <summary>If the list is open with an item highlighted, picks it, closes the list and returns the action event.</summary>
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
