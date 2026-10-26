using Avalonia.Controls;

namespace YPool.Client.Hosting;

/// <summary>A window's border on the page (knows its window, for <see cref="PageWindowSystem.Windows"/>).</summary>
internal sealed class PageWindowChrome(PageWindow window) : Border
{
    public PageWindow Window { get; } = window;
}
