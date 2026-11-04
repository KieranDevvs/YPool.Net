using System.Collections.Generic;
using SkiaSharp;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Input widget scenes (text boxes, combo boxes, check boxes, radio buttons, arrows) built with the C# widgets,
/// against the same scenes recorded from the original applet (tools/ui-reference/GalleryInputs.java), pixel for
/// pixel. Scenes with a focused text box stop its blink timer and force the caret phase, as the recording side does.
/// </summary>
public class GalleryInputsTests(ITestOutputHelper output)
{
    private const string LongText = "This line of text is much longer than the box that shows it";

    private static readonly string[] TableColors =
    [
        "Classic", "Aqua", "Apricot", "Azure", "Berry", "Black", "Blush", "Bronze", "Cerise", "Charcoal", "Cherry",
        "Copper", "Coral", "Crimson", "Denim", "Emerald", "Forest", "Fuchsia", "Gold", "Indigo",
    ];

    private readonly YahooComponent[] _widgets = new YahooComponent[16];

    private static void Row(YahooControl container, YahooComponent comp, int row) => container.Add(comp, 18, 0, 0, 1, 1, 0, row, 4, 4, 4, 4);

    private static YahooComboBox Combo(TimerEngine timerEngine, params string[] items)
    {
        var combo = new YahooComboBox(timerEngine);

        foreach (var item in items)
        {
            combo.AddItem(item);
        }

        return combo;
    }

    private void Build(string scene, YahooContainer container, TimerEngine timerEngine)
    {
        // Text-box scenes are only grey, white and black; a coloured background keeps them above the
        // blank-scene guard (more than 3 colours).
        if (scene is "inputs_typed" or "inputs_focused" or "inputs_caret" or "inputs_scrolled")
        {
            container.SetBackColor(new RgbColor(0x88aeb2));
        }

        switch (scene)
        {
            case "inputs_text":
            {
                _widgets[0] = new YahooTextBox(timerEngine, 100);
                Row(container, _widgets[0], 0);
                Row(container, new YahooTextBox(timerEngine, "Hello world", 100), 1);

                var off = new YahooTextBox(timerEngine, "Disabled", 100);
                off.SetEnabled(false);
                Row(container, off, 2);

                var colored = new YahooTextBox(timerEngine, "Yellow box", 100);
                colored.SetBackColor(new RgbColor(0xffffcc));
                colored.SetForeColor(new RgbColor(0x000080));
                Row(container, colored, 3);

                Row(container, new YahooTextBox(timerEngine, LongText, 120), 4);
                Row(container, new YahooNumericTextBox(timerEngine, "30", 20), 5);

                var say = new YahooControl();
                var sayLabel = new YahooLabel("Say:");
                sayLabel.SetBackColor(new RgbColor(0xccccff));
                say.Add(sayLabel, 1, 1, 0, 0);
                say.Add(new YahooTextBox(timerEngine, 200), 1, 1, 1, 0, false);
                Row(container, say, 6);

                break;
            }
            case "inputs_typed":
                _widgets[0] = new YahooTextBox(timerEngine, 150);
                Row(container, _widgets[0], 0);
                _widgets[1] = new YahooNumericTextBox(timerEngine, "", 20);
                Row(container, _widgets[1], 1);
                break;

            case "inputs_selection":
                _widgets[0] = new YahooTextBox(timerEngine, "Select part of this", 150);
                Row(container, _widgets[0], 0);
                _widgets[1] = new YahooTextBox(timerEngine, "Drag to select text", 150);
                Row(container, _widgets[1], 1);
                _widgets[2] = new YahooTextBox(timerEngine, LongText, 150);
                Row(container, _widgets[2], 2);
                break;

            case "inputs_focused":
                _widgets[0] = new YahooTextBox(timerEngine, 150);
                Row(container, _widgets[0], 0);
                _widgets[1] = new YahooTextBox(timerEngine, "Not focused", 150);
                Row(container, _widgets[1], 1);
                break;

            case "inputs_caret":
                _widgets[0] = new YahooTextBox(timerEngine, "Caret in the middle", 150);
                Row(container, _widgets[0], 0);
                break;

            case "inputs_scrolled":
                _widgets[0] = new YahooTextBox(timerEngine, LongText, 120);
                Row(container, _widgets[0], 0);
                _widgets[1] = new YahooTextBox(timerEngine, LongText, 120);
                Row(container, _widgets[1], 1);
                break;

            case "inputs_combo":
            {
                Row(container, Combo(timerEngine, "Public", "Protected", "Private"), 0);

                var off = Combo(timerEngine, "Public", "Protected", "Private");
                off.SetEnabled(false);
                Row(container, off, 1);

                var ghost = Combo(timerEngine, "White", "Green", "Red", "Ghost");
                ghost.Select(3);
                Row(container, ghost, 2);

                var colored = new YahooComboBox(timerEngine);
                colored.SetColors(RgbColor.Black, new RgbColor(0x999966), new RgbColor(0xcccc99), RgbColor.Black, RgbColor.White, RgbColor.DarkGray);
                colored.AddItem("Classic");
                colored.AddItem("Aqua");
                Row(container, colored, 3);

                break;
            }
            case "inputs_combo_open":
                _widgets[0] = Combo(timerEngine, "Public", "Protected", "Private");
                Row(container, _widgets[0], 0);
                Row(container, new YahooComponent(120, 60), 1);
                break;
            case "inputs_combo_scroll":
            {
                Row(container, new YahooComponent(140, 240), 0);
                var colors = Combo(timerEngine, TableColors);
                colors.Select(16);
                _widgets[0] = colors;
                Row(container, colors, 1);

                break;
            }
            case "inputs_checks":
            {
                _widgets[0] = new YahooCheckBox("Sound", null, true);
                Row(container, _widgets[0], 0);
                _widgets[1] = new YahooCheckBox("Small Windows");
                Row(container, _widgets[1], 1);

                var rated = new YahooCheckBox("Rated", null, true);
                rated.SetEnabled(false);
                Row(container, rated, 2);

                var off = new YahooCheckBox("Allow Force Forfeit");
                off.SetEnabled(false);
                Row(container, off, 3);

                _widgets[2] = new YahooCheckBox("Pressed");
                Row(container, _widgets[2], 4);

                var colored = new YahooCheckBox("Ignore", null, true);
                colored.SetBackColor(new RgbColor(0x88aeb2));
                Row(container, colored, 5);

                break;
            }
            case "inputs_radios":
            {
                var training = new YahooCheckBox("8-Ball Training", null, true);
                Row(container, training, 0);
                var nine = new YahooCheckBox("9-Ball Training", training, false);
                Row(container, nine, 1);
                _widgets[0] = new YahooCheckBox("8-Ball", nine, false);
                Row(container, _widgets[0], 2);
                var nineGame = new YahooCheckBox("9-Ball", (YahooCheckBox)_widgets[0], false);
                nineGame.SetEnabled(false);
                Row(container, nineGame, 3);

                var none = new YahooCheckBox("None", null, true);
                Row(container, none, 4);
                _widgets[1] = new YahooCheckBox("Weak", none, false);
                Row(container, _widgets[1], 5);
                Row(container, new YahooCheckBox("Strong", (YahooCheckBox)_widgets[1], false), 6);

                break;
            }
            case "inputs_arrows":
            {
                var strip = new YahooControl();
                strip.SetBackColor(new RgbColor(0x2d6d2b));

                for (var direction = 0; direction < 4; direction++)
                {
                    var arrow = new ArrowControl(direction, 14, 20);
                    arrow.SetVisible(true);
                    strip.Add(arrow, 10, 0, 0, 1, 1, direction, 0, 4, 4, 4, 0);
                }

                var aim = new ArrowControl(2, 10, 20);
                aim.SetForeColor(RgbColor.Red);
                aim.SetVisible(true);
                strip.Add(aim, 10, 0, 0, 1, 1, 4, 0, 4, 4, 4, 0);
                strip.Add(new ArrowControl(1, 14, 20), 10, 0, 0, 1, 1, 5, 0, 4, 4, 4, 4);
                var big = new ArrowControl(0, 31, 31);
                big.SetVisible(true);
                strip.Add(big, 10, 0, 0, 1, 1, 6, 0, 4, 4, 4, 4);
                Row(container, strip, 0);

                break;
            }
        }
    }

    private static int WorldLeft(Headless headless, YahooComponent comp) => comp.GetWorldLeft(headless.Container);

    private static int WorldTop(Headless headless, YahooComponent comp) => comp.GetWorldTop(headless.Container);

    internal static void Click(Headless headless, YahooComponent comp, int offsetX, int offsetY)
    {
        headless.Send(MouseEventKind.Down, WorldLeft(headless, comp) + offsetX, WorldTop(headless, comp) + offsetY);
        headless.Send(MouseEventKind.Up, WorldLeft(headless, comp) + offsetX, WorldTop(headless, comp) + offsetY);
    }

    internal static void Type(Headless headless, string text)
    {
        foreach (var character in text)
        {
            headless.Send(KeyEventKind.Press, character);
        }
    }

    internal static void Key(Headless headless, KeyCode key, ModifierKeys modifiers, int times)
    {
        for (var i = 0; i < times; i++)
        {
            headless.Send(KeyEventKind.ActionPress, key, modifiers);
        }
    }

    internal static void FocusCanvas(Headless headless) => headless.Container.DispatchEvent(new FocusEvent(headless.Container, gained: true));

    /// <summary>Stops the box's blink timer and forces the caret phase (as GalleryInputs.freeze does).</summary>
    private static void Freeze(YahooComponent box, bool on)
    {
        var textBox = (YahooTextBox)box;
        textBox.BlinkTimer.Stop();
        textBox.CursorOn = on;
        textBox.Invalidate();
    }

    private void Act(string scene, Headless headless)
    {
        switch (scene)
        {
            case "inputs_typed":
                FocusCanvas(headless);
                Click(headless, _widgets[1], 5, 5);
                Type(headless, "456");

                Click(headless, _widgets[0], 5, 5);
                Type(headless, "Hi th´ere!!");
                headless.Send(KeyEventKind.Press, KeyCode.BackSpace);
                Key(headless, KeyCode.Left, 0, 2);
                Type(headless, "~n");

                Freeze(_widgets[0], true);
                break;

            case "inputs_selection":
            {
                FocusCanvas(headless);
                Click(headless, _widgets[2], 5, 5);
                Key(headless, KeyCode.End, 0, 1);
                Key(headless, KeyCode.Home, ModifierKeys.Shift, 1);

                Click(headless, _widgets[0], 5, 5);
                Key(headless, KeyCode.End, 0, 1);
                Key(headless, KeyCode.Left, ModifierKeys.Shift, 4);

                var x = WorldLeft(headless, _widgets[1]);
                var y = WorldTop(headless, _widgets[1]) + 5;
                headless.Send(MouseEventKind.Down, x + 12, y);
                headless.Send(MouseEventKind.Drag, x + 40, y);
                headless.Send(MouseEventKind.Drag, x + 70, y);
                headless.Send(MouseEventKind.Up, x + 70, y);

                Freeze(_widgets[1], true);

                break;
            }
            case "inputs_focused":
                FocusCanvas(headless);
                Click(headless, _widgets[0], 5, 5);
                Freeze(_widgets[0], true);
                Freeze(_widgets[1], false);
                break;

            case "inputs_caret":
                FocusCanvas(headless);
                Click(headless, _widgets[0], 50, 5);
                Freeze(_widgets[0], true);
                break;

            case "inputs_scrolled":
                FocusCanvas(headless);
                Click(headless, _widgets[1], 5, 5);
                Key(headless, KeyCode.End, 0, 1);
                Type(headless, " more");
                Key(headless, KeyCode.Left, 0, 40);
                Freeze(_widgets[1], true);
                break;

            case "inputs_combo_open":
            {
                var combo = (YahooComboBox)_widgets[0];
                Click(headless, combo.ArrowButton, 7, 7);
                YahooComponent list = combo.DropDown!;
                headless.Send(MouseEventKind.Move, WorldLeft(headless, list) + 20, WorldTop(headless, list) + 20);

                break;
            }
            case "inputs_combo_scroll":
            {
                var combo = (YahooComboBox)_widgets[0];
                Click(headless, combo.ArrowButton, 7, 7);
                YahooComponent list = combo.DropDown!;
                var bar = WorldLeft(headless, list) + list.Width - 6;
                var top = WorldTop(headless, list);
                headless.Send(MouseEventKind.Down, bar, top + 100);
                headless.Send(MouseEventKind.Drag, bar, top + 130);
                headless.Send(MouseEventKind.Up, bar, top + 130);
                headless.Send(MouseEventKind.Move, WorldLeft(headless, list) + 20, top + 50);

                break;
            }
            case "inputs_checks":
                Click(headless, _widgets[0], 5, 5);
                Click(headless, _widgets[1], 30, 5);
                headless.Send(MouseEventKind.Down, WorldLeft(headless, _widgets[2]) + 5, WorldTop(headless, _widgets[2]) + 5);
                break;

            case "inputs_radios":
                Click(headless, _widgets[0], 5, 5);
                Click(headless, _widgets[0], 5, 5);
                headless.Send(MouseEventKind.Down, WorldLeft(headless, _widgets[1]) + 5, WorldTop(headless, _widgets[1]) + 5);
                break;
        }

        headless.Container.RequestRepaint();
    }

    [Theory]
    [InlineData("inputs_text")]
    [InlineData("inputs_typed")]
    [InlineData("inputs_selection")]
    [InlineData("inputs_focused")]
    [InlineData("inputs_caret")]
    [InlineData("inputs_scrolled")]
    [InlineData("inputs_combo")]
    [InlineData("inputs_combo_open")]
    [InlineData("inputs_combo_scroll")]
    [InlineData("inputs_checks")]
    [InlineData("inputs_radios")]
    [InlineData("inputs_arrows")]
    public void SceneMatchesBaseline(string scene)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));
        Assert.True(ColourCount(expected) > 3, "the baseline scene is blank");

        using var headless = new Headless();
        Build(scene, headless.Container, headless.Processor.Timers);
        headless.Show();
        Act(scene, headless);

        using var actual = headless.Snapshot();
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");
        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, $"gallery_{scene}")}");

        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.True(differences.Count <= AllowedDifferences(scene), $"{differences.Count} pixels differ");
    }

    /// <summary>
    /// Zero everywhere except inputs_typed: its 7 pixels are on the acute accent of "é" and the tilde of "ñ"
    /// (glyph hinting of accents, see PrimitiveTests); the text advances, caret and frame are identical.
    /// </summary>
    /// <summary>Distinct colours in a bitmap (stands in for <c>Rendering.ColourCount</c> in the merged tree).</summary>
    private static int ColourCount(SKBitmap bitmap)
    {
        var colours = new HashSet<uint>();

        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                colours.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        return colours.Count;
    }

    private static int AllowedDifferences(string scene) => scene == "inputs_typed" ? 7 : 0;
}
