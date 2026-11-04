using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>Behaviour of the input widgets: events in, state and action events out.</summary>
public class InputWidgetTests
{
    /// <summary>Shows one widget (with <paramref name="spaceBelow"/> pixels under it, room for a drop-down) and focuses the canvas.</summary>
    private static (Headless H, T W) Show<T>(Func<TimerEngine, T> make, int spaceBelow = 0)
        where T : YahooComponent
    {
        var headless = new Headless();
        var widget = make(headless.Processor.Timers);
        headless.Container.Add(widget, 18, 0, 0, 1, 1, 0, 0, 4, 4, 4, 4);

        if (spaceBelow > 0)
        {
            headless.Container.Add(new YahooComponent(10, spaceBelow), 18, 0, 0, 1, 1, 0, 1);
        }

        headless.Show();
        GalleryInputsTests.FocusCanvas(headless);

        return (headless, widget);
    }

    private static List<ActionEvent> Actions(Headless headless) => headless.Unhandled.OfType<ActionEvent>().ToList();

    [Fact]
    public void TextBoxTypingEditingAndEnter()
    {
        var (headless, box) = Show(timerEngine => new YahooTextBox(timerEngine, 150));

        using (headless)
        {
            GalleryInputsTests.Click(headless, box, 5, 5);
            Assert.True(box.Focused);

            GalleryInputsTests.Type(headless, "Hi th´ere!!");
            Assert.Equal("Hi thére!!", box.GetText());

            headless.Send(KeyEventKind.Press, KeyCode.BackSpace);
            GalleryInputsTests.Key(headless, KeyCode.Left, 0, 2);
            GalleryInputsTests.Type(headless, "~n");
            Assert.Equal("Hi thérñe!", box.GetText());

            GalleryInputsTests.Type(headless, "^x"); // no accented x: the accent, then the letter
            Assert.Equal("Hi thérñ^xe!", box.GetText());

            headless.Send(KeyEventKind.Press, KeyCode.Delete);
            Assert.Equal("Hi thérñ^x!", box.GetText());

            headless.Send(KeyEventKind.Press, KeyCode.Enter);
            var action = Assert.Single(Actions(headless));
            Assert.Same(box, action.Target);
            Assert.Equal("Hi thérñ^x!", action.Argument);
        }
    }

    [Fact]
    public void TextBoxKeyboardSelectionAndClipboard()
    {
        var (headless, box) = Show(timerEngine => new YahooTextBox(timerEngine, "Select part of this", 150));
        string? clip = null;
        YahooTextBox.ClipboardSet = text => clip = text;
        YahooTextBox.ClipboardGet = () => clip;

        try
        {
            using (headless)
            {
                GalleryInputsTests.Click(headless, box, 5, 5);
                GalleryInputsTests.Key(headless, KeyCode.End, 0, 1);
                GalleryInputsTests.Key(headless, KeyCode.Left, ModifierKeys.Shift, 4);
                Assert.Equal("this", box.GetSelectedText());

                headless.Send(KeyEventKind.Press, KeyCode.ControlX, ModifierKeys.Control);
                Assert.Equal("this", clip);
                Assert.Equal("Select part of ", box.GetText());
                Assert.Null(box.GetSelectedText());

                GalleryInputsTests.Key(headless, KeyCode.Home, 0, 1);
                headless.Send(KeyEventKind.Press, KeyCode.ControlV, ModifierKeys.Control);
                Assert.Equal("thisSelect part of ", box.GetText());

                GalleryInputsTests.Key(headless, KeyCode.End, ModifierKeys.Shift, 1);
                GalleryInputsTests.Type(headless, "!");
                Assert.Equal("this!", box.GetText());
            }
        }
        finally
        {
            YahooTextBox.ClipboardSet = null;
            YahooTextBox.ClipboardGet = null;
        }
    }

    [Fact]
    public void ControlASelectsAllTheText()
    {
        var (headless, box) = Show(timerEngine => new YahooTextBox(timerEngine, "Select all of this", 150));
        string? clip = null;
        YahooTextBox.ClipboardSet = text => clip = text;

        try
        {
            using (headless)
            {
                GalleryInputsTests.Click(headless, box, 5, 5);
                headless.Send(KeyEventKind.Press, KeyCode.ControlA, ModifierKeys.Control);
                Assert.Equal("Select all of this", box.GetSelectedText());

                headless.Send(KeyEventKind.Press, KeyCode.ControlC, ModifierKeys.Control);
                Assert.Equal("Select all of this", clip);

                GalleryInputsTests.Type(headless, "x");
                Assert.Equal("x", box.GetText());

                box.SetText("");
                headless.Send(KeyEventKind.Press, KeyCode.ControlA, ModifierKeys.Control);
                Assert.Null(box.GetSelectedText());
            }
        }
        finally
        {
            YahooTextBox.ClipboardSet = null;
        }
    }

    [Fact]
    public void TextBoxMouseDragSelectsAndScrollFollowsCaret()
    {
        var (headless, box) = Show(timerEngine => new YahooTextBox(timerEngine, "Drag to select text", 150));

        using (headless)
        {
            var x = box.GetWorldLeft(headless.Container);
            var y = box.GetWorldTop(headless.Container) + 5;
            headless.Send(MouseEventKind.Down, x + 12, y);
            headless.Send(MouseEventKind.Drag, x + 70, y);
            headless.Send(MouseEventKind.Up, x + 70, y);
            Assert.Equal("ag to sele", box.GetSelectedText());

            box.SetText(new string('w', 100));
            headless.Snapshot();
            Assert.True(box.ScrollStart > 0);
            GalleryInputsTests.Key(headless, KeyCode.Home, 0, 1);
            headless.Snapshot();
            Assert.Equal(0, box.ScrollStart);
        }
    }

    [Fact]
    public void TextBoxCaretBlinksOnTimerAndOnlyWhenFocused()
    {
        var (headless, box) = Show(timerEngine => new YahooTextBox(timerEngine, 100));

        using (headless)
        {
            var before = box.CursorOn;
            headless.Snapshot(330);
            Assert.NotEqual(before, box.CursorOn);
            Assert.False(box.Focused);
            GalleryInputsTests.Click(headless, box, 5, 5);
            Assert.True(box.Focused);
            headless.Container.DispatchEvent(new FocusEvent(headless.Container, gained: false));
            Assert.False(box.Focused);
        }
    }

    [Fact]
    public void DisabledTextBoxIgnoresInput()
    {
        var (headless, box) = Show(timerEngine => new YahooTextBox(timerEngine, "Off", 100));

        using (headless)
        {
            box.SetEnabled(false);
            GalleryInputsTests.Click(headless, box, 5, 5);
            Assert.Null(headless.Container.FocusedComponent);
        }
    }

    [Fact]
    public void NumericTextBoxKeepsTwoCharacters()
    {
        var (headless, box) = Show(timerEngine => new YahooNumericTextBox(timerEngine, "", 20));

        using (headless)
        {
            GalleryInputsTests.Click(headless, box, 5, 5);
            GalleryInputsTests.Type(headless, "456");
            Assert.Equal("45", box.GetText());
        }
    }

    [Fact]
    public void ComboOpensHighlightsAndPicks()
    {
        var (headless, combo) = Show(timerEngine =>
        {
            var comboBox = new YahooComboBox(timerEngine);
            comboBox.AddItem("Public");
            comboBox.AddItem("Protected");
            comboBox.AddItem("Private");

            return comboBox;
        }, 80);

        using (headless)
        {
            Assert.Equal("Public", combo.TextBox.GetText());

            GalleryInputsTests.Click(headless, combo.ArrowButton, 7, 7);
            var list = Assert.IsType<ComboDropDown>(combo.DropDown);
            Assert.Same(list, headless.Container.FocusedComponent);

            var listX = list.GetWorldLeft(headless.Container);
            var listY = list.GetWorldTop(headless.Container);
            headless.Send(MouseEventKind.Move, listX + 20, listY + 20);
            Assert.Equal(1, combo.HighlightIndex);

            headless.Send(MouseEventKind.Down, listX + 20, listY + 40);
            Assert.Null(combo.DropDown);
            Assert.Equal(2, combo.ItemIndex);
            Assert.Equal("Private", combo.TextBox.GetText());

            var action = Assert.Single(Actions(headless));
            Assert.Same(combo, action.Target);
            Assert.Equal("Private", action.Argument);
        }
    }

    [Fact]
    public void ComboClosesOnClickElsewhereAndDisabledDoesNotOpen()
    {
        var (headless, combo) = Show(timerEngine =>
        {
            var comboBox = new YahooComboBox(timerEngine);
            comboBox.AddItem("A");
            comboBox.AddItem("B");

            return comboBox;
        }, 80);

        using (headless)
        {
            GalleryInputsTests.Click(headless, combo.ArrowButton, 7, 7);
            Assert.NotNull(combo.DropDown);
            GalleryInputsTests.Click(headless, combo.TextBox, 3, 3);
            Assert.Null(combo.DropDown);

            combo.SetEnabled(false);
            GalleryInputsTests.Click(headless, combo.ArrowButton, 7, 7);
            Assert.Null(combo.DropDown);

            combo.Select(1);
            Assert.Equal("B", combo.TextBox.GetText());
            Assert.Empty(Actions(headless));
        }
    }

    [Fact]
    public void CheckBoxToggles()
    {
        var (headless, box) = Show(_ => new YahooCheckBox("Sound", null, true));

        using (headless)
        {
            GalleryInputsTests.Click(headless, box, 5, 5);
            Assert.False(box.IsChecked);
            GalleryInputsTests.Click(headless, box, 30, 5);
            Assert.True(box.IsChecked);
            Assert.Equal([false, true], Actions(headless).Select(uiEvent => (bool)uiEvent.Argument!));
            box.SetEnabled(false);
            GalleryInputsTests.Click(headless, box, 5, 5);
            Assert.True(box.IsChecked);
        }
    }

    [Fact]
    public void RadioRingKeepsOneChecked()
    {
        var headless = new Headless();

        using (headless)
        {
            var first = new YahooCheckBox("A", null, true);
            var second = new YahooCheckBox("B", first, false);
            var third = new YahooCheckBox("C", second, false);

            headless.Container.Add(first, 0, 0, 2);
            headless.Container.Add(second, 0, 1, 2);
            headless.Container.Add(third, 0, 2, 2);
            headless.Show();

            Assert.Same(second, first.NextInGroup);
            Assert.Same(third, second.NextInGroup);
            Assert.Same(first, third.NextInGroup);

            GalleryInputsTests.Click(headless, third, 5, 5);
            Assert.Equal([false, false, true], new[] { first, second, third }.Select(x => x.IsChecked));

            GalleryInputsTests.Click(headless, third, 5, 5); // a checked radio can't be unchecked
            Assert.True(third.IsChecked);

            second.SetChecked(true);
            Assert.Equal([false, true, false], new[] { first, second, third }.Select(x => x.IsChecked));
            Assert.Single(Actions(headless));
        }
    }

    [Fact]
    public void ArrowPolygonsMatchBaseline()
    {
        // The original's vertices for arrows at (0, 0), 14x20, in each direction.
        var up = Arrow.Create(0, 0, 14, 20, 0);
        Assert.Equal([7, 13, 11, 11, 2, 2, 0, 7], up.XPoints.Take(up.NPoints));
        Assert.Equal([0, 9, 9, 19, 19, 9, 9, 0], up.YPoints.Take(up.NPoints));
        var right = Arrow.Create(0, 0, 14, 20, 1);
        Assert.Equal([19, 10, 10, 0, 0, 10, 10, 19], right.XPoints.Take(right.NPoints));
        Assert.Equal([7, 13, 11, 11, 2, 2, 0, 7], right.YPoints.Take(right.NPoints));
        var control = new ArrowControl(1, 14, 20);
        Assert.Equal((20, 14), (control.GetPreferredWidth(), control.GetPreferredHeight()));
    }
}
