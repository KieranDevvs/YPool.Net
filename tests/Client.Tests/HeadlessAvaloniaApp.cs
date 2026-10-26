using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Simple;
using YPool.Client.Tests;

[assembly: AvaloniaTestApplication(typeof(HeadlessAvaloniaApp))]

namespace YPool.Client.Tests;

/// <summary>The Avalonia app for <c>[AvaloniaFact]</c> tests (real layout and input, headless).</summary>
public sealed class HeadlessAvaloniaApp : Application
{
#pragma warning disable YP0006 // Avalonia looks this method up by its name.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<HeadlessAvaloniaApp>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
#pragma warning restore YP0006

    public override void Initialize() => Styles.Add(new SimpleTheme());
}
