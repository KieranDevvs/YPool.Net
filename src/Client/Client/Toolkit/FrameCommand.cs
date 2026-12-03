using System;

namespace YPool.Client.Toolkit;

/// <summary>
/// Something a window's own buttons do, offered where the buttons can't be seen (the menu over a table's game on a
/// phone): <paramref name="Run"/> presses the button, as a click would.
/// </summary>
public sealed record FrameCommand(string Label, bool Enabled, Action Run);
