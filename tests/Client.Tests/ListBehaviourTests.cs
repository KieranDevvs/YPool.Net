using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>Events → state for the list widgets (sorting, selection, scrolling, wrapping, avatar list).</summary>
public class ListBehaviourTests
{
    private sealed class KeySort : Sort<int[]>
    {
        public override int Compare(int[] a, int[] b) => a[0] < b[0] ? -1 : a[0] == b[0] ? 0 : 1;
    }

    [Fact]
    public void QuickSortLeavesTiesInTheOriginalOrder()
    {
        int[] keys = [3, 1, 2, 3, 1, 2, 0, 3, 1, 2, 2, 0, 1, 3, 0];
        List<int[]> items = [.. keys.Select((key, index) => new[] { key, index })];
        var sort = new KeySort();
        sort.QuickSort(items);
        // Printed by y.utils.Sort.quickSort on the same input.
        Assert.Equal([11, 6, 14, 12, 8, 1, 4, 9, 10, 2, 5, 13, 0, 3, 7], items.Select(item => item[1]));
        Assert.Equal(7, sort.BinarySearch(items, [2, 99]));
    }

    private static (Headless H, YahooListBox List) PlayerList()
    {
        var headless = new Headless();
        var list = GalleryListsTests.PlayerList(4);
        headless.Container.Add(list, 0, 0, 4);
        GalleryListsTests.FillPlayers(list);
        headless.Show();

        return (headless, list);
    }

    private static string[] Names(YahooListBox list) => [.. list.Items.Select(item => item.Cells[0])];

    [Fact]
    public void HeaderClickSortsByThatColumn()
    {
        var (headless, list) = PlayerList();

        using (headless)
        {
            // Column 0: friends (blue) first, then by admin flag (descending), then by name.
            Assert.Equal("cue_ball_kate", Names(list)[0]);
            Assert.Equal("kitchen_rail", Names(list)[1]);
            Assert.Equal("lucky_break", Names(list)[2]);
            var input = new GalleryListsTests.Input(headless);
            input.Click(list.Header.GetWorldLeft(headless.Container) + list.ColumnLeft[1] + 5, list.Header.GetWorldTop(headless.Container) + 4);
            Assert.Equal(1, list.SortColumn);
            Assert.Equal(["minnesota_fats", "Sharpshooter", "pool_shark77"], Names(list)[..3]);
            Assert.Equal("provisional", list.Items[^1].Cells[1]);
        }
    }

    [Fact]
    public void ClickSelectsAndDoubleClickFiresAction()
    {
        var (headless, list) = PlayerList();

        using (headless)
        {
            YahooComponent canvas = list.View.Canvas;
            var x = canvas.GetWorldLeft(headless.Container) + list.ColumnLeft[1] + 5;
            var y = canvas.GetWorldTop(headless.Container) + list.ItemHeight + 2;
            var input = new GalleryListsTests.Input(headless);
            input.Click(x, y);
            Assert.Same(list.Items[1], list.GetSelected());
            Assert.Equal(1, list.GetClickedColumn());
            var select = Assert.Single(headless.Unhandled.OfType<ListSelectEvent>());
            Assert.Equal(1, select.Argument);

            // 300 ms after the first press (Send adds 1000).
            input.When -= 1700;
            input.Send(MouseEventKind.Down, x, y);
            var action = Assert.Single(headless.Unhandled.OfType<ActionEvent>());
            Assert.Same(list, action.Target);
            Assert.Equal(1, action.Argument);
            Assert.Same(list.Items[1], list.GetSelected());

            // Below the last row: deselects, no event.
            headless.Unhandled.Clear();
            list.Clear();
            input.Click(x, y);
            Assert.Null(list.GetSelected());
            Assert.Empty(headless.Unhandled);
        }
    }

    [Fact]
    public void ScrollBarMovesByLineAndPageAndDrag()
    {
        var (headless, list) = PlayerList();

        using (headless)
        {
            var view = list.View;
            var bar = view.VScrollBar;
            int barX = bar.GetWorldLeft(headless.Container) + 7, by = bar.GetWorldTop(headless.Container);
            var input = new GalleryListsTests.Input(headless);
            var rows = list.Size();
            Assert.Equal(rows * list.ItemHeight, view.ContentHeight);

            input.Click(barX, by + bar.Height - 5);
            Assert.Equal(list.ItemHeight, view.ScrollTop);
            Assert.Equal(list.ItemHeight, bar.GetValue());
            input.Click(barX, by + 5);
            Assert.Equal(0, view.ScrollTop);
            input.Click(barX, by + 5);
            Assert.Equal(0, view.ScrollTop);

            input.Click(barX, by + bar.Height - 18);
            Assert.Equal(view.ViewHeight, view.ScrollTop);

            // Dragging the thumb far down stops at the end.
            input.Click(barX, by + bar.Height - 18);
            input.Click(barX, by + bar.Height - 18);
            var end = view.ContentHeight - view.ViewHeight;
            Assert.Equal(end, view.ScrollTop);
            // As in Java, the thumb's position is only updated when the bar paints.
            headless.Snapshot().Dispose();
            input.Send(MouseEventKind.Down, barX, by + bar.Height - 20);
            input.Send(MouseEventKind.Drag, barX, by + 16);
            input.Send(MouseEventKind.Up, barX, by + 16);
            Assert.True(view.ScrollTop < end);
        }
    }

    [Fact]
    public void ChatWrapsAndFollowsUnlessScrolledUp()
    {
        using var headless = new Headless();
        var list = new YahooListBox(3, 120, 1, -1, null, false, false, true, null);
        list.SetWrapLines(true);
        headless.Container.Add(list, 0, 0, 4);
        headless.Show();
        list.Append("one two three four five six seven eight nine ten");
        Assert.True(list.Size() > 1);
        Assert.StartsWith("  ", list.Items[1].Cells[0]);
        Assert.All(list.Items, item => Assert.True(list.FontMetrics!.StringWidth(item.Cells[0]) <= list.WrapWidth - 4 || !item.Cells[0].Trim().Contains(' ')));

        for (var i = 0; i < 5; i++)
        {
            list.Append($"line {i}");
        }

        var view = list.View;
        Assert.Equal(view.ContentHeight - view.ViewHeight, view.ScrollTop);

        // Scroll up a page: new text no longer scrolls the list (paint first: the thumb is placed when painting).
        headless.Snapshot().Dispose();
        var input = new GalleryListsTests.Input(headless);
        var bar = view.VScrollBar;
        input.Click(bar.GetWorldLeft(headless.Container) + 7, bar.GetWorldTop(headless.Container) + 17);
        Assert.True(list.ScrollLocked);

        var top = view.ScrollTop;
        list.Append("more");
        Assert.Equal(top, view.ScrollTop);

        list.ResumeAutoScroll();
        Assert.False(list.ScrollLocked);
        Assert.Equal(view.ContentHeight - view.ViewHeight, view.ScrollTop);
    }

    [Fact]
    public void ChatIsCappedAt256Rows()
    {
        using var headless = new Headless();
        var list = new YahooListBox(3, 120, 1, -1, null, false, false, true, null);
        headless.Container.Add(list, 0, 0, 4);
        headless.Show();

        for (var i = 0; i < 300; i++)
        {
            list.Append($"x{i}");
        }

        Assert.Equal(256, list.Size());
        Assert.Equal("x44", list.Items[0].Cells[0]);
    }

    [Fact]
    public void FitTextAddsDots()
    {
        var metrics = FontMetrics.For(YahooComponent.DefaultFont);
        Assert.Equal("hello", YahooList.FitText("hello", metrics, 100));
        var fitted = YahooList.FitText("eightball_eddie", metrics, 40);
        Assert.EndsWith("..", fitted);
        Assert.True(metrics.StringWidth(fitted) <= 38);
    }

    [Fact]
    public void AvatarListSelectsByClickAndRemoves()
    {
        using var headless = new Headless();
        var list = new AvatarList(32);
        headless.Container.Add(list, 0, 0, 4);

        for (var i = 0; i < 4; i++)
        {
            list.Add(new YahooImage(GalleryListsTests.Avatar(i)));
        }

        headless.Show();
        Assert.Equal(0, list.GetCurrentAvatar());
        Assert.True(list.GetEntry(0).IsSelected);

        YahooComponent canvas = list.List.Canvas;
        new GalleryListsTests.Input(headless).Click(canvas.GetWorldLeft(headless.Container) + 4, canvas.GetWorldTop(headless.Container) + 20);
        Assert.Equal(1, list.GetCurrentAvatar());
        Assert.False(list.GetEntry(0).IsSelected);
        Assert.Equal(headless.Container.GetForeColor(), list.GetEntry(1).BackColor);

        list.RemoveAt(0);
        Assert.Equal(0, list.GetCurrentAvatar());
        Assert.Equal(3 * 16, list.List.ContentHeight);

        list.Clear();
        Assert.Equal(0, list.Size());
        Assert.Equal(-1, list.GetCurrentAvatar());
    }
}
