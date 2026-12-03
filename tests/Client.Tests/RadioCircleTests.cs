using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>The radio button's circle, drawn in code, gives the original's image pixel for pixel.</summary>
public class RadioCircleTests
{
    /// <summary>The original's 12x12 radio circle (an image in the original), transparent white where nothing is drawn.</summary>
    private static readonly int[] ExpectedPixels =
    [
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F),
        unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF7F7F7F), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0xFF000000), unchecked((int)0xFF000000), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF),
        unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFF000000), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFF7F7F7F), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF), unchecked((int)0xFFDFDFDF),
        unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
        unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0xFFFFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF), unchecked((int)0x00FFFFFF),
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheRadioCircleIsTheOriginalsImage(bool pressed)
    {
        using var headless = new Headless();
        var first = new YahooCheckBox("First");
        var second = new YahooCheckBox(new YahooLabel("Second"), first, false);
        headless.Container.Add(first, 1, 1, 0, 0);
        headless.Container.Add(second, 1, 1, 0, 1);
        headless.Show();
        first.Pressed = pressed;
        first.Indicator.Invalidate();
        headless.Container.RequestRepaint();
        using var snapshot = headless.Snapshot();

        var left = first.Indicator.GetWorldLeft(headless.Container);
        var top = first.Indicator.GetWorldTop(headless.Container);
        // Under the circle: the box's background, and inside it the face (white, light grey when pressed).
        var background = (uint)snapshot.GetPixel(left, top);
        var face = pressed ? (uint)RgbColor.LightGray.Value : 0xffffffffu;

        for (var y = 0; y < 12; y++)
        {
            for (var x = 0; x < 12; x++)
            {
                var original = (uint)ExpectedPixels[y * 12 + x];
                var under = x >= 2 && x < 10 && y >= 2 && y < 10 ? face : background;
                var expected = original >> 24 == 0 ? under : original;
                Assert.True(expected == (uint)snapshot.GetPixel(left + 1 + x, top + 1 + y), $"({x},{y}): {expected:x8} expected, {(uint)snapshot.GetPixel(left + 1 + x, top + 1 + y):x8} drawn");
            }
        }
    }
}
