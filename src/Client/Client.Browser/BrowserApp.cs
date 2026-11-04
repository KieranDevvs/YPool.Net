using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Simple;
using YPool.Client.Audio;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;
using YPool.Client.Hosting;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;

namespace YPool.Client.Browser;

/// <summary>
/// The room in a browser page: the frames are windows on the page (<see cref="PageWindowSystem"/>), the game
/// connection is a WebSocket, sounds go through Web Audio and settings into the browser's storage.
/// </summary>
internal sealed class BrowserApp : Application
{
    /// <summary>The bundled sans font: the browser has no system fonts for the title bars and the exit page.</summary>
    public const string FontFamilyName = "avares://YPool.Client/Assets/Fonts#Liberation Sans";

    private static readonly HttpClient Http = new();

    /// <summary>The applet parameters (<see cref="WebClientParameters"/>).</summary>
    public static Dictionary<string, string> Parameters { get; set; } = [];

    private PageWindowSystem? _windows;

    public override void Initialize() => Styles.Add(new SimpleTheme());

    /// <summary>The windows' title bar icon: the Yahoo! logo.</summary>
    private static Bitmap TitleIcon()
    {
        using var stream = typeof(BrowserApp).Assembly.GetManifestResourceStream("YPool.Client.Browser.Assets.window-icon.png")
            ?? throw new InvalidOperationException("missing the window icon");

        return new Bitmap(stream);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime page)
        {
            _windows = new PageWindowSystem
            {
                Zoom = double.TryParse(Parameters.GetValueOrDefault("zoom"), CultureInfo.InvariantCulture, out var zoom) && zoom > 0 ? zoom : 1,
                TitleFont = new FontFamily(FontFamilyName),
                TitleIcon = TitleIcon(),
            };
            YahooFrame.WindowSystem = _windows;
            YahooContainer.AdaptiveRepaint = false;
            BrowserInterop.SetTitle(Parameters.GetValueOrDefault("page_title") ?? "YPool.Net");

            ClientSettings.SmoothMotion = ReadSetting("smoothMotion", false);
            ClientSettings.SmoothMotionChanged += on => BrowserInterop.SetSetting("smoothMotion", on ? "true" : "false");
            ClientPlatform.OpenUrl = BrowserInterop.OpenUrl;
            // Fetched by the browser: the image's site must allow it.
            ClientPlatform.LoadImage = (url, loaded) => HostServices.LoadImage(Http, url, loaded);
            ClientPlatform.PlaySound = new SoundPlayer(new WebAudioSoundOutput()).Play;
            ClientPlatform.ScreenSize = () => _windows.ScreenSize;
            ClientPlatform.SaveFile = SaveFile;
            ClientPlatform.OpenFile = () => HostServices.OpenShotFileAsync(_windows?.View);

            var (screenWidth, screenHeight) = _windows.ScreenSize;
            var shots = new ShotRecorder { Enabled = ReadSetting("shotRecording", true), SmoothMotion = () => ClientSettings.SmoothMotion };
            shots.EnabledChanged += on => BrowserInterop.SetSetting("shotRecording", on ? "true" : "false");
            var options = new ClientOptions
            {
                ScreenSizeStatus = HostServices.ScreenSizeStatus(screenWidth, screenHeight),
                Transports = new WebSocketTransportFactory(new Uri(Parameters[WebClientParameters.GameSocket])),
                ShotRecorder = shots,
            };

            var applet = new RoomApplet(Parameters, Http, options);
            applet.Processor.Error += exception => Console.Error.WriteLine(exception);
            PoolTableWindow.Register(applet);
            ClientClock.Register(applet.Tick);

            // Closing the room (its close button, or Exit Games): the page says so and offers to come back.
            ClientPlatform.Exit = () => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                applet.Close();
                ClientClock.Unregister(applet.Tick);
                page.MainView = ExitPage();
            });

            page.MainView = _windows.View;
            applet.Start();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static bool ReadSetting(string key, bool fallback) => BrowserInterop.GetSetting(key) switch
    {
        "true" => true,
        "false" => false,
        _ => fallback,
    };

    /// <summary>The shot recorder's Export: the browser downloads the file.</summary>
    private static Task<string?> SaveFile(string name, byte[] data)
    {
        BrowserInterop.Download(name, "application/json", data);

        return Task.FromResult<string?>(name);
    }

    /// <summary>What the page shows after leaving the room (the applet's page went away with it).</summary>
    private static Control ExitPage()
    {
        var again = new Button
        {
            Content = "Enter the room again",
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 16, 0, 0),
        };
        again.Click += (_, _) => BrowserInterop.Reload();

        var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new TextBlock { Text = "You have left the game room.", FontSize = 18, Foreground = Brushes.White });
        panel.Children.Add(again);

        return new Border { Background = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x66)), Child = panel };
    }
}
