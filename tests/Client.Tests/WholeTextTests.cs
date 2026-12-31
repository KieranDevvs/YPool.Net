using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>Text that is cut off where it stands is shown whole when the mouse or a finger rests on it.</summary>
[Collection("windows")]
public class WholeTextTests
{
    private const string LongName = "somebody_with_a_name_this_long_1";
    private const string OtherName = "somebody_with_a_name_this_long_2";
    private static readonly TableOptions Rated = new() { Rated = true };

    private static string? Shown(YahooComponent component) => Pointer.Find<WholeTextBox>(Pointer.Lay(component)).SingleOrDefault()?.Text;

    private static void Touch(YahooComponent component, MouseEventKind kind, int stray = 0)
    {
        var container = Pointer.Lay(component);
        container.DispatchEvent(new MouseEvent(container, ClientTime.NowMilliseconds, kind,
            component.GetWorldLeft(container) + component.Width / 2 + stray, component.GetWorldTop(container) + component.Height / 2) { Hand = 7, IsTouch = true });
    }

    /// <summary>All that <paramref name="component"/> would show whole, wherever the mouse rests on it.</summary>
    private static HashSet<string> WholeTexts(YahooComponent component)
    {
        Pointer.Lay(component);
        var texts = new HashSet<string>();

        for (var y = 0; y < component.Height; y += 4)
        {
            for (var x = 0; x < component.Width; x += 4)
            {
                if (component.WholeTextAt(x, y) is { } text)
                {
                    texts.Add(text);
                }
            }
        }

        return texts;
    }

    private static SeatNameLabel NameOf(PoolTableWindow window, string name) => Pointer.Find<SeatNameLabel>(window.Container!).First(label => label.WholeTextAt(1, 1) == name);

    [Fact]
    public void TheMouseRestsOnANameAtTheTable()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, LongName, OtherName);
        var window = table.WindowOf(LongName);
        var label = NameOf(window, OtherName);

        Pointer.Send(label, MouseEventKind.Move);
        room.RunFor(300);
        Assert.Null(Shown(label));
        room.RunFor(400);
        Assert.Equal(OtherName, Shown(label));

        // It is only looked at: the mouse goes on, and so does the box.
        Pointer.Send(window.QuitButton, MouseEventKind.Move);
        Assert.Null(Shown(label));

        // A press does what it always did.
        Pointer.Send(label, MouseEventKind.Move);
        room.RunFor(700);
        Pointer.Click(label);
        Assert.Null(Shown(label));
        room.RunFor(300);
        Assert.Single(table.AppletOf(LongName).InformationTable);
    }

    [Fact]
    public void AFingerRestsOnANameAtTheTable()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, LongName, OtherName);
        var label = NameOf(table.WindowOf(LongName), OtherName);

        Touch(label, MouseEventKind.Down);
        room.RunFor(300);
        Touch(label, MouseEventKind.Drag, 5);
        room.RunFor(400);
        Assert.Equal(OtherName, Shown(label));

        // Nothing comes of the press.
        Touch(label, MouseEventKind.Up);
        room.RunFor(300);
        Assert.Null(Shown(label));
        Assert.Empty(table.AppletOf(LongName).InformationTable);

        // A tap opens the window about the player, as ever.
        Touch(label, MouseEventKind.Down);
        Touch(label, MouseEventKind.Up);
        room.RunFor(1_000);
        Assert.Null(Shown(label));
        Assert.Single(table.AppletOf(LongName).InformationTable);
    }

    [Fact]
    public void WhatFitsIsNotShownAgain()
    {
        using var room = new SimulatedRoom();
        var table = new SimulatedTable(room, Rated, "alice", "bob");
        var window = table.WindowOf("alice");
        Assert.All(Pointer.Find<SeatNameLabel>(window.Container!), label => Assert.Empty(WholeTexts(label)));
        Assert.Empty(WholeTexts(window.Container!.IdList.View.Canvas));
        Assert.Empty(WholeTexts(table.AppletOf("alice").IdList.View.Canvas));
        Assert.Empty(WholeTexts(table.AppletOf("alice").TableList.Canvas));
    }

    [Fact]
    public void TheListsShowNamesAndDescriptionsWhole()
    {
        using var room = new SimulatedRoom();
        var description = string.Join(' ', Enumerable.Repeat("friendly game", 14));
        var table = new SimulatedTable(room, new TableOptions { Rated = true, Description = description }, LongName, OtherName);
        var watchers = Enumerable.Range(3, 5).Select(number => $"somebody_with_a_name_this_long_{number}").ToArray();

        foreach (var watcher in watchers)
        {
            table.Come(watcher);
        }

        room.RunFor(300);
        var applet = table.AppletOf(LongName);
        var tables = WholeTexts(applet.TableList.Canvas);
        Assert.Contains(LongName, tables);
        Assert.Contains(OtherName, tables);
        Assert.Contains(tables, text => text.Contains(description, StringComparison.Ordinal));
        Assert.Contains(tables, text => watchers.All(text.Contains));
        Assert.Contains(watchers[0], WholeTexts(applet.IdList.View.Canvas));
        Assert.Contains(watchers[0], WholeTexts(table.WindowOf(LongName).Container!.IdList.View.Canvas));

    }

    /// <summary>Two players whose names differ in the last letter can be told apart, to boot the right one.</summary>
    [Fact]
    public void TheBootListHasRoomForAnyName()
    {
        using var room = new SimulatedRoom();
        var widest = new string('W', 32);
        var table = new SimulatedTable(room, Rated, "alice", widest);
        var applet = table.AppletOf("alice");
        applet.OpenBootFrame(applet.Tables[1]!);
        var boot = Assert.Single(room.Windows.VisibleFrames.OfType<IdFrame>());
        Pointer.Lay(boot.List);
        Assert.Equal(widest, Assert.Single(boot.List.Items).Cells[0]);
        Assert.Empty(WholeTexts(boot.List.View.Canvas));
    }
}
