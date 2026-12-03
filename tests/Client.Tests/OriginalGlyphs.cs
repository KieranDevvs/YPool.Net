using System.Runtime.CompilerServices;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>
/// The tests compare with the original's pixels, so their surfaces draw its glyphs, without the hand fixes
/// (GlyphFixTests covers those).
/// </summary>
internal static class OriginalGlyphs
{
    [ModuleInitializer]
    internal static void UseThem() => CanvasSurface.DefaultSettings = RenderSettings.Original;
}
