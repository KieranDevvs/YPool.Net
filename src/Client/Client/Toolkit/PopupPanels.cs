namespace YPool.Client.Toolkit;

/// <summary>Pop-up panels shown next to the control that opens them (the table window's colour and cue panels).</summary>
internal static class PopupPanels
{
    /// <summary>Moves <paramref name="panel"/> into <paramref name="anchor"/>'s container (keeping its position); returns that container.</summary>
    private static YahooControl? EnsureHost(YahooComponent? panel, YahooComponent? anchor)
    {
        if (panel is null || anchor is null)
        {
            return null;
        }

        var host = anchor.GetContainer();

        if (host is null)
        {
            return panel.GetParent();
        }

        if (panel.GetParent() != host)
        {
            var oldParent = panel.GetParent();
            var left = panel.Left;
            var top = panel.Top;
            oldParent?.Remove(panel);
            host.Add(panel, left, top, true);
        }

        return host;
    }

    /// <summary>Moves <paramref name="panel"/> above its siblings (in its anchor's container).</summary>
    public static void BringToFront(YahooComponent? panel, YahooComponent? anchor)
    {
        var parent = EnsureHost(panel, anchor);

        if (panel is null || parent is null)
        {
            return;
        }

        var left = panel.Left;
        var top = panel.Top;
        parent.Remove(panel);
        parent.Add(panel, left, top, true);
    }

    /// <summary>
    /// Places <paramref name="panel"/> just above <paramref name="anchor"/> (below it if there's no room above), in
    /// the anchor's container.
    /// </summary>
    public static void PositionNear(YahooComponent? panel, YahooComponent? anchor)
    {
        if (panel is null || anchor is null)
        {
            return;
        }

        var host = EnsureHost(panel, anchor);

        if (host is null)
        {
            return;
        }

        var left = anchor.GetWorldLeft(host) - 4;
        var dropdownTop = anchor.GetWorldTop(host);
        var top = dropdownTop - panel.Height - 6;

        if (top < 0)
        {
            top = dropdownTop + anchor.Height + 6;
        }

        panel.SetLocation(left, top, true);
    }
}
