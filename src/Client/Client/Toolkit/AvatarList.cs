using System.Collections.Generic;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.AvatarList</c>: a black-framed scrolling column of components (the avatar images of the
/// options dialog), one of which is current (drawn with swapped colours).
/// </summary>
public class AvatarList : YahooControl
{
    /// <summary>Java <c>items</c>.</summary>
    private readonly List<AvatarListEntry> _entries = [];

    /// <summary>Java <c>cm_b</c>: the components, as added.</summary>
    private readonly List<YahooComponent> _components = [];

    /// <summary>Java <c>cm_c</c>.</summary>
    public readonly ComponentList List;

    /// <summary>Java <c>cm_d</c>: the current entry (-1: none).</summary>
    private int _current = -1;

    /// <param name="height">The list's canvas height.</param>
    public AvatarList(int height)
        : base(0)
    {
        List = new ComponentList(height);
        var top = new YahooComponent(1, 1);
        var left = new YahooComponent(1, 1);
        var bottom = new YahooComponent(1, 1);

        top.SetBackColor(RgbColor.Black);
        left.SetBackColor(RgbColor.Black);
        bottom.SetBackColor(RgbColor.Black);

        Add(top, 2, 1, 0, 0, false);
        Add(left, 1, 1, 0, 1, false);
        Add(bottom, 2, 1, 0, 2, false);
        Add(List, 1, 1, 1, 1, false);
    }

    /// <summary>Java <c>add</c>: appends a component (the first one becomes current).</summary>
    public void Add(YahooComponent component)
    {
        _components.Add(component);
        var entry = new AvatarListEntry(this, component);
        entry.SetEntryColors(GetForeColor(), GetBackColor(), GetFaceColor(), GetDarkColor(), GetLightColor(), GetShadowColor());
        _entries.Add(entry);
        List.Append(entry);

        if (_current == -1)
        {
            CurrentAvatar = 0;
        }
    }

    /// <summary>Java <c>Ku</c>.</summary>
    public int CurrentAvatar
    {
        get => _current;
        set
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                _entries[i].SetSelected(i == value);
            }

            _current = value;
        }
    }

    /// <summary>Java <c>Lu</c>: removes everything.</summary>
    public void Clear()
    {
        while (_components.Count > 0)
        {
            RemoveAt(0);
        }
    }

    /// <summary>Java <c>Nu</c>.</summary>
    public void RemoveAt(int index)
    {
        if (_current == index)
        {
            CurrentAvatar = -1;
        }

        if (index < _current)
        {
            _current--;
        }

        List.RemoveAt(index);
        _entries.RemoveAt(index);
        _components.RemoveAt(index);
    }

    /// <summary>Java <c>Pu</c>: an entry was clicked.</summary>
    public void Select(AvatarListEntry entry) => CurrentAvatar = _entries.IndexOf(entry);

    public int Size() => _entries.Count;

    /// <summary>The entry wrapping component <paramref name="index"/>.</summary>
    public AvatarListEntry GetEntry(int index) => _entries[index];
}
