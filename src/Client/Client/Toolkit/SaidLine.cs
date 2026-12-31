using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>A line of a chat (<see cref="YahooListBox.Said"/>).</summary>
/// <param name="Text">What was said, and by whom.</param>
/// <param name="Color">Its colour.</param>
/// <param name="Avatar">The avatar before it, or -1.</param>
public readonly record struct SaidLine(string Text, RgbColor? Color, int Avatar = -1);
