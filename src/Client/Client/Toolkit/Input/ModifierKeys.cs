using System;

namespace YPool.Client.Toolkit.Input;

/// <summary>The modifier keys held (Meta is also the right mouse button).</summary>
[Flags]
public enum ModifierKeys
{
    None = 0,
    Shift = 1,
    Control = 2,
    Meta = 4,
    Alt = 8,
}
