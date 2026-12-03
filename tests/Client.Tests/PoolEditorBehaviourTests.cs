using System.Collections.Generic;
using SkiaSharp;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool;

namespace YPool.Client.Tests;

/// <summary>The editors and the select-type dialog: input and what reaches their owner.</summary>
public class PoolEditorBehaviourTests
{
    private sealed class Owner : ITableColorEditorOwner, ICueControlEditorOwner, IColorChannelSliderOwner, ISelectTypeDialogOwner
    {
        public List<string> Log { get; } = [];

        public void SetCustomTableColorPanelVisible(bool visible) => Log.Add($"colorPanel:{visible}");

        public void HandleCustomTableColorChange(RgbColor color) => Log.Add($"color:{color.RedChannel},{color.GreenChannel},{color.BlueChannel}");

        public void SetCueControlPanelVisible(bool visible) => Log.Add($"cuePanel:{visible}");

        public void HandleCueControlChange(int tapUnits, int maxUnits, int accelDelayMs, int accelRampMs) =>
            Log.Add($"cue:{tapUnits},{maxUnits},{accelDelayMs},{accelRampMs}");

        public void HandleTableColorSliderChange(char channel, int value) => Log.Add($"slider:{channel}={value}");

        public IStringLookup GetApplet() => new ClientStringLookup(YPool.Client.Core.Text.ClientStrings.Load("us"));

        public void SelectMyGroup(BallGroup group) => Log.Add($"type:{(int)group}");
    }

    private static (Headless H, T Panel) Show<T>(T panel)
        where T : YahooComponent
    {
        var headless = new Headless();
        headless.Container.Add(panel, 10, 0, 0, 1, 1, 0, 0, 6, 6, 6, 6);
        headless.Show();

        return (headless, panel);
    }

    /// <summary>The editor's pixels, painted after something left <paramref name="font"/> set (or nothing did).</summary>
    private static byte[] PaintedAfter(YahooComponent editor, Font? font)
    {
        editor.SetBounds(0, 0, editor.GetPreferredWidth(), editor.GetPreferredHeight());
        using var bitmap = new SKBitmap(editor.Width, editor.Height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var graphics = new Graphics(canvas, RenderSettings.Exact, editor.Width, editor.Height);
        graphics.SetFont(font);
        editor.Clipped = true;
        editor.Paint(new YahooGraphics { Graphics = graphics });

        return bitmap.Bytes;
    }

    /// <summary>
    /// The editors draw their text in their own font, the graphics' own, whatever font what painted before them left
    /// set (as the pool table's captions do: PoolAreaBehaviourTests.CaptionsKeepTheirFont).
    /// </summary>
    [Fact]
    public void TheEditorsKeepTheirFont()
    {
        var owner = new Owner();
        var bold = new Font(Graphics.DefaultFont.Name, FontStyle.Bold, 20);

        foreach (var editor in new YahooComponent[] { new TableColorEditor(owner), new CueControlEditor(owner) })
        {
            var alone = PaintedAfter(editor, null);
            Assert.True(editor.Width > 100 && editor.Height > 100);
            Assert.Contains(alone, value => value != 0xff);
            Assert.Equal(alone, PaintedAfter(editor, bold));
            Assert.Equal(alone, PaintedAfter(editor, YahooComponent.DefaultFont));
        }
    }

    [Fact]
    public void TableColorEditorSlidersAndCloseBox()
    {
        var owner = new Owner();
        var (headless, editor) = Show(new TableColorEditor(owner));

        using (headless)
        {
            // hidden: clicks pass through it and it paints nothing
            Assert.False(editor.Clipped);
            Assert.True(editor.HitTestDisabled);
            Assert.False(editor.OnMouseDown(new MouseEvent(editor, 0, MouseEventKind.Down, 100, 34)));
            editor.Clipped = true;
            editor.HitTestDisabled = false;
            // the green row (y 60): x 54 + 62 is the middle
            headless.Send(MouseEventKind.Down, 6 + 54 + 62, 6 + 58);
            Assert.Equal(new RgbColor(45, 128, 43), editor.GetColor());
            Assert.Equal(["color:45,128,43"], owner.Log);
            // the drag stays on the row it started on, clamped to the track
            headless.Send(MouseEventKind.Drag, 6 + 54 + 500, 6 + 34);
            Assert.Equal(new RgbColor(45, 255, 43), editor.GetColor());
            headless.Send(MouseEventKind.Up, 6, 6);

            headless.Send(MouseEventKind.Down, 6 + 0, 6 + 90);
            Assert.Equal(new RgbColor(45, 255, 0), editor.GetColor());
            headless.Send(MouseEventKind.Up, 6, 6);

            owner.Log.Clear();
            headless.Send(MouseEventKind.Down, 6 + 236 - 13, 6 + 10);
            Assert.Equal(["colorPanel:False"], owner.Log);

            editor.SetColor(new RgbColor(1, 2, 3));
            Assert.Equal(new RgbColor(1, 2, 3), editor.GetColor());
        }
    }

    [Fact]
    public void CueControlEditorSlidersDefaultButtonAndFormatting()
    {
        var owner = new Owner();
        var (headless, editor) = Show(new CueControlEditor(owner) { Clipped = true, HitTestDisabled = false });

        using (headless)
        {
            Assert.Equal("0.115d", editor.FormatValue(0)); // 8 units of 0.00025 rad
            Assert.Equal("0.50s", editor.FormatValue(2));
            Assert.Equal("0.90s", editor.FormatValue(3));
            // the delay row: x 70 + 54 is half of 0..3000
            headless.Send(MouseEventKind.Down, 6 + 70 + 54, 6 + 86);
            headless.Send(MouseEventKind.Up, 6 + 70 + 54, 6 + 86);
            Assert.Equal(1500, editor.AccelerationDelayMilliseconds);
            Assert.Equal(["cue:8,8,1500,900"], owner.Log);
            Assert.Equal("1.50s", editor.FormatValue(2));
            // max: clamped to 1..140
            headless.Send(MouseEventKind.Down, 6 + 70 + 108, 6 + 60);
            Assert.Equal(140, editor.MaxUnits);
            Assert.Equal("2.005d", editor.FormatValue(1));
            headless.Send(MouseEventKind.Up, 0, 0);

            owner.Log.Clear();
            headless.Send(MouseEventKind.Down, 6 + 176 + 5, 6 + 130 + 5);
            Assert.Equal(["cue:8,8,500,900"], owner.Log);
            Assert.Equal((8, 8, 500, 900), (editor.TapUnits, editor.MaxUnits, editor.AccelerationDelayMilliseconds, editor.AccelerationRampMilliseconds));

            owner.Log.Clear();
            headless.Send(MouseEventKind.Down, 6 + 252 - 13, 6 + 10);
            Assert.Equal(["cuePanel:False"], owner.Log);

            editor.SetValues(0, 999, -5, 99999);
            Assert.Equal((1, 140, 0, 5000), (editor.TapUnits, editor.MaxUnits, editor.AccelerationDelayMilliseconds, editor.AccelerationRampMilliseconds));
        }
    }

    [Fact]
    public void CueSpriteDirectionControlIsClamped()
    {
        var table = new PoolTestTable(PoolTestTable.Props());
        table.Area.CueSprite.SetDirectionControl(0, 0, -1, 1);
        Assert.Equal((1, 1, 0L, 100L), table.Area.CueSprite.DirectionControl);
        table.Area.CueSprite.SetDirectionControl(50, 200, 9999, 9999);
        Assert.Equal((40, 140, 3000L, 5000L), table.Area.CueSprite.DirectionControl);
    }

    [Fact]
    public void ColorChannelSliderReportsItsChannel()
    {
        var owner = new Owner();
        var (headless, slider) = Show(new ColorChannelSlider(owner, 'g', RgbColor.Green));

        using (headless)
        {
            headless.Send(MouseEventKind.Down, 6 + 8 + 65, 6 + 10);
            Assert.Equal(128, slider.Value);
            headless.Send(MouseEventKind.Drag, 6 + 8 + 65, 6 + 10);
            Assert.Equal(["slider:g=128"], owner.Log);
            slider.Value = 300;
            Assert.Equal(255, slider.Value);
        }
    }

    [Fact]
    public void SelectTypeDialogChoosesAGroupAndCloses()
    {
        foreach (var solids in new[] { true, false })
        {
            var owner = new Owner();
            using var headless = new Headless();
            headless.Container.Add(new YahooComponent(320, 200), 1, 1, 0, 0);
            headless.Show();

            var dialog = new SelectTypeDialog(owner, headless.Container);
            headless.Container.RequestRepaint();
            headless.Snapshot(1000).Dispose();
            Assert.Contains(dialog, headless.Container.Children);

            var button = solids ? dialog.SolidsButton : dialog.StripesButton;
            var x = button.GetWorldLeft(headless.Container) + 5;
            var y = button.GetWorldTop(headless.Container) + 5;
            headless.Send(MouseEventKind.Down, x, y);
            headless.Send(MouseEventKind.Up, x, y);

            Assert.Equal([solids ? "type:1024" : "type:2048"], owner.Log);
            Assert.DoesNotContain(dialog, headless.Container.Children);
        }
    }
}
