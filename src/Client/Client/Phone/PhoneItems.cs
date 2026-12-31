using System.Collections.Generic;
using System.Linq;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Phone;

/// <summary>
/// The client's own buttons, boxes and lists as a phone shows them, and what comes of using them there. A window is read as it is laid
/// out, from top to bottom, so one that is new or changed needs nothing here. Only what is shown can be used.
/// </summary>
internal sealed class PhoneItems
{
    private readonly Dictionary<YahooComponent, int> _numbers = [];
    private readonly Dictionary<int, YahooComponent> _shown = [];
    private int _last;

    /// <summary>All is described anew: what isn't there any more can't be used.</summary>
    public void Begin() => _shown.Clear();

    /// <summary>What was described is all there is.</summary>
    public void End()
    {
        foreach (var gone in _numbers.Where(pair => !_shown.ContainsKey(pair.Value)).Select(pair => pair.Key).ToList())
        {
            _numbers.Remove(gone);
        }
    }

    public int NumberOf(YahooComponent component)
    {
        if (!_numbers.TryGetValue(component, out var number))
        {
            _numbers[component] = number = ++_last;
        }

        _shown[number] = component;

        return number;
    }

    public PhoneItem Button(YahooButton button) => new(PhoneItemKind.Button, NumberOf(button), CaptionOf(button), button.IsEnabled);

    /// <summary>What is in a window or a part of one. The dialogs over it are none of it.</summary>
    public List<PhoneItem> Describe(YahooControl control)
    {
        var items = new List<PhoneItem>();
        AddAll(items, control);

        return items;
    }

    /// <summary>The dialogs open over <paramref name="control"/>, each before those over it.</summary>
    public static IEnumerable<YahooDialog> DialogsIn(YahooControl control)
    {
        foreach (var child in control.Children.OfType<YahooControl>())
        {
            if (child is YahooDialog dialog)
            {
                yield return dialog;
            }

            foreach (var inner in DialogsIn(child))
            {
                yield return inner;
            }
        }
    }

    private void AddAll(List<PhoneItem> items, YahooControl control)
    {
        foreach (var child in control.Children.OrderBy(child => child.Row).ThenBy(child => child.Column))
        {
            if (child is not YahooDialog && (control.LayoutMode != 2 || child.Column == control.Card))
            {
                Add(items, child);
            }
        }
    }

    private void Add(List<PhoneItem> items, YahooComponent component)
    {
        switch (component)
        {
            case YahooButton button:
                if (CaptionOf(button).Length > 0)
                {
                    items.Add(Button(button));
                }

                break;
            case YahooCheckBox box:
                items.Add(new PhoneItem(box.NextInGroup == box ? PhoneItemKind.TickBox : PhoneItemKind.Choice, NumberOf(box), CaptionOf(box), box.IsEnabled, box.IsChecked));
                break;
            case YahooComboBox box:
                items.Add(new PhoneItem(PhoneItemKind.DropDown, NumberOf(box), "", !box.Disabled, Choices: [.. box.Items], Chosen: box.ItemIndex));
                break;
            case YahooTextBox box:
                items.Add(new PhoneItem(box.EchoChar == '\0' ? PhoneItemKind.TextBox : PhoneItemKind.Password, NumberOf(box), box.GetText(), box.Enabled));
                break;
            case YahooListBox { WrapLines: true } list:
                items.Add(new PhoneItem(PhoneItemKind.Chat, NumberOf(list), Lines: [.. list.Said.Select(line => Line(line))]));
                break;
            case YahooListBox list:
                items.Add(new PhoneItem(PhoneItemKind.List, NumberOf(list), IsEnabled: list.Selectable, Choices: [.. list.Items.Select(TextOf)],
                    Chosen: list.Selected is { } selected ? list.Items.IndexOf(selected) : -1));
                break;
            case AvatarList list:
                items.Add(new PhoneItem(PhoneItemKind.Pictures, NumberOf(list), Choices: [.. Enumerable.Range(0, list.Size()).Select(entry => PictureIn(list.GetEntry(entry)) ?? "")],
                    Chosen: list.CurrentAvatar));
                break;
            case YahooImage image:
                if (PhonePictures.AddressOf(image.Image) is { } picture)
                {
                    items.Add(new PhoneItem(PhoneItemKind.Picture, Picture: picture));
                }

                break;
            case YahooLabel label:
                if (TextTrimming.Trim(label.Caption).Length > 0)
                {
                    // A box without words of its own is followed by them.
                    if (items is [.., { Kind: PhoneItemKind.TickBox, Text: "" } box])
                    {
                        items[^1] = box with { Text = TextTrimming.Trim(label.Caption) };

                        break;
                    }

                    items.Add(new PhoneItem(PhoneItemKind.Text, Text: TextTrimming.Trim(label.Caption)));
                }

                break;
            case PanelTab:
                break;
            case YahooPannel panel:
                items.Add(new PhoneItem(PhoneItemKind.Tab, Text: panel.Title));
                AddAll(items, panel);
                break;
            case YahooControl inner:
                AddAll(items, inner);
                break;
        }
    }

    /// <summary>A line of a chat, with <paramref name="picture"/> before it.</summary>
    public static PhoneLine Line(SaidLine line, string? picture = null) => new(line.Text, ColorOf(line.Color), picture);

    /// <summary>A colour as CSS has it.</summary>
    public static string? ColorOf(RgbColor? color) => color is null ? null : $"#{color.RedChannel:x2}{color.GreenChannel:x2}{color.BlueChannel:x2}";

    private static string TextOf(ListItem item) => string.Join("  ", item.Cells.Where(cell => cell.Length > 0));

    /// <summary>The words on a button or beside a tick box: its caption may have a picture in it too.</summary>
    private static string CaptionOf(YahooControl control) =>
        control.Children.Select(child => child is YahooLabel label ? TextTrimming.Trim(label.Caption) : child is YahooControl inner ? CaptionOf(inner) : "")
            .FirstOrDefault(text => text.Length > 0) ?? "";

    private static string? PictureIn(YahooControl control) =>
        control.Children.Select(child => child is YahooImage image ? PhonePictures.AddressOf(image.Image) : child is YahooControl inner ? PictureIn(inner) : null)
            .FirstOrDefault(picture => picture is not null);

    /// <summary>The player has pressed, ticked, picked or typed something. It does what the same does in the client's own windows.</summary>
    /// <param name="number">What they used.</param>
    /// <param name="value">What they typed, or the number of what they picked.</param>
    public void Use(int number, string value)
    {
        switch (_shown.GetValueOrDefault(number))
        {
            case YahooButton { IsEnabled: true } button:
                button.DoEvent(new ActionEvent(button));
                break;
            case YahooCheckBox { IsEnabled: true } box when !box.IsChecked || box.NextInGroup == box:
                box.Click();
                box.DoEvent(new ActionEvent(box, box.IsChecked));
                break;
            case YahooComboBox box when int.TryParse(value, out var index):
                box.Pick(index);
                break;
            case YahooTextBox { Enabled: true } box:
                box.SetText(box is YahooNumericTextBox && value.Length > 2 ? value[..2] : value);
                break;
            case YahooListBox { Selectable: true } list when int.TryParse(value, out var row) && row >= 0 && row < list.Items.Count:
                list.Selected = list.Items[row];
                list.DoEvent(new ListSelectEvent(list, row));
                break;
            case AvatarList list when int.TryParse(value, out var entry) && entry >= 0 && entry < list.Size():
                list.CurrentAvatar = entry;
                break;
        }
    }

    /// <summary>The Enter key in a text box.</summary>
    public void Enter(int number)
    {
        if (_shown.GetValueOrDefault(number) is YahooTextBox { Enabled: true } box)
        {
            box.DoEvent(new ActionEvent(box, box.GetText()));
        }
    }

    /// <summary>The window's close button.</summary>
    public void Close(int number)
    {
        if (_shown.GetValueOrDefault(number)?.GetContainer() is YahooContainer { Owner: YahooFrame frame })
        {
            frame.OnCloseRequested();
        }
    }
}
