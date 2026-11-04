using System;
using Xunit;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Toolkit scenes built with the C# widgets, against the same scenes recorded from the original applet
/// (tools/ui-reference/Gallery.java), pixel for pixel.
/// </summary>
public class GalleryTests(ITestOutputHelper output)
{
    private static void Build(string scene, YahooContainer container)
    {
        switch (scene)
        {
            case "labels":
            {
                container.Add(new YahooLabel("Left aligned"), 1, 1, 0, 0);
                container.Add(new YahooLabel("Centred", TextAlignment.Center, 120), 1, 1, 0, 1);
                container.Add(new YahooLabel("Right", TextAlignment.Right, 120), 1, 1, 0, 2);
                container.Add(new YahooLabel("Two\nlines"), 1, 1, 0, 3);

                var big = new YahooLabel("Bold 14");
                big.SetFont(0, FontStyle.Bold, 14);
                container.Add(big, 1, 1, 0, 4);

                var blue = new YahooLabel("Blue on yellow");
                blue.SetForeColor(RgbColor.Blue);
                blue.SetBackColor(new RgbColor(0xffffcc));
                container.Add(blue, 1, 1, 0, 5);

                break;
            }
            case "buttons":
            {
                container.Add(new YahooButton("Play Now"), 0, 0, 2);
                container.Add(new YahooButton("Create Table"), 0, 1, 2);
                var off = new YahooButton("Start Game");
                off.SetEnabled(false);
                container.Add(off, 0, 2, 2);
                var colored = new YahooButton("Exit Games");
                colored.SetColors(RgbColor.Black, new RgbColor(0x999966), new RgbColor(0xcccc99), RgbColor.Black, RgbColor.White, RgbColor.DarkGray);
                container.Add(colored, 0, 3, 2);
                container.Add(new YahooButton("Pressed"), 0, 4, 2);

                break;
            }
            case "dialog_ok":
            case "dialog_yesno":
                container.SetBackColor(new RgbColor(0x999966));
                container.Add(new YahooComponent(300, 200), 1, 1, 0, 0);
                break;

            case "panels":
                container.SetBackColor(new RgbColor(0x88aeb2));
                container.Add(new YahooPannel("Table Type", new YahooButton("Public"), new RgbColor(0x336699), RgbColor.White), 0, 0, 4);
                container.Add(new YahooPannel("Options", new YahooLabel("8-ball."), new RgbColor(0x336699), RgbColor.White), 0, 1, 4);
                break;
        }
    }

    private sealed class Strings : IStringLookup
    {
        public string LookupString(TextId id) => id switch
        {
            TextId.AlertDialogTitle => "Message",
            TextId.AlertDialogOk => "OK",
            TextId.Yes => "Yes",
            TextId.No => "No",
            _ => "X",
        };
    }

    private sealed class NoAnswer : IYesNoHandler
    {
        public void HandleNo(YesNoDialog dialog)
        {
        }

        public void HandleYes(YesNoDialog dialog)
        {
        }
    }

    private static void Act(string scene, Headless headless)
    {
        if (scene == "dialog_ok")
        {
            _ = new OkDialog(headless.Container, "You have been booted from table 3.", new Strings());
        }

        if (scene == "dialog_yesno")
        {
            _ = new YesNoDialog(new Strings(), headless.Container, "A game is running at table 5.\nDo you want to watch?", new NoAnswer());
        }

        if (scene.StartsWith("dialog_", StringComparison.Ordinal))
        {
            headless.Container.RequestRepaint(); // dialogs are overlays: they appear with the next repaint
        }

        if (scene == "buttons")
        {
            var button = headless.Container.Children[4];
            headless.Send(MouseEventKind.Down, button.GetWorldLeft(headless.Container) + 5, button.GetWorldTop(headless.Container) + 5);
            headless.Container.RequestRepaint();
        }
    }

    [Theory]
    [InlineData("labels")]
    [InlineData("buttons")]
    [InlineData("panels")]
    [InlineData("dialog_ok")]
    [InlineData("dialog_yesno")]
    public void SceneMatchesBaseline(string scene)
    {
        using var expected = Rendering.Load(TestData.PathOf("ui", "gallery", $"{scene}.png"));

        using var headless = new Headless();
        Build(scene, headless.Container);
        headless.Show();
        Act(scene, headless);

        using var actual = headless.Snapshot();
        output.WriteLine($"baseline {expected.Width}x{expected.Height}, C# {actual.Width}x{actual.Height}");
        var differences = Rendering.Differences(expected, actual);
        output.WriteLine($"{differences.Count} pixels differ: {Rendering.SaveComparison(expected, actual, $"gallery_{scene}")}");

        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        Assert.True(Rendering.ColourCount(expected) > 3, "the baseline scene is blank: nothing to compare");
        Assert.Empty(differences);
    }
}
