using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Themes.Simple;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;
using YPool.Client.Hosting;
using YPool.Client.Room;
using YPool.Client.Toolkit;

namespace YPool.Client.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        App.Args = args;
        var builder = AppBuilder.Configure<App>().UsePlatformDetect().UseSkia();

        if (OperatingSystem.IsWindows())
        {
            builder = builder.With(WindowsOptions(args));
        }

        return builder.StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// How Avalonia presents frames on Windows: <c>--composition winui|dcomp|dxgi|redirect</c> (env
    /// <c>YPOOL_COMPOSITION</c>) and <c>--rendering angle|wgl|software|vulkan</c> (env <c>YPOOL_RENDERING</c>).
    /// Each falls back to Avalonia's own order if the choice isn't available.
    /// </summary>
    internal static Win32PlatformOptions WindowsOptions(string[] args)
    {
        string? ReadOption(string name, string environmentVariable)
        {
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == $"--{name}")
                {
                    return args[i + 1].ToLowerInvariant();
                }
            }

            return Environment.GetEnvironmentVariable(environmentVariable)?.ToLowerInvariant();
        }

        var options = new Win32PlatformOptions();
        Win32CompositionMode? composition = ReadOption("composition", "YPOOL_COMPOSITION") switch
        {
            "winui" => Win32CompositionMode.WinUIComposition,
            "dcomp" => Win32CompositionMode.DirectComposition,
            "dxgi" => Win32CompositionMode.LowLatencyDxgiSwapChain,
            "redirect" => Win32CompositionMode.RedirectionSurface,
            _ => null,
        };

        if (composition is { } compositionMode)
        {
            options.CompositionMode = [compositionMode, Win32CompositionMode.WinUIComposition, Win32CompositionMode.DirectComposition, Win32CompositionMode.RedirectionSurface];
        }

        Win32RenderingMode? rendering = ReadOption("rendering", "YPOOL_RENDERING") switch
        {
            "angle" => Win32RenderingMode.AngleEgl,
            "wgl" => Win32RenderingMode.Wgl,
            "software" => Win32RenderingMode.Software,
            "vulkan" => Win32RenderingMode.Vulkan,
            _ => null,
        };

        if (rendering is { } renderingMode)
        {
            options.RenderingMode = [renderingMode, Win32RenderingMode.AngleEgl, Win32RenderingMode.Software];
        }

        ChosenPresentation = $"composition {composition?.ToString() ?? "default"}, rendering {rendering?.ToString() ?? "default"}";

        return options;
    }

    internal static string ChosenPresentation { get; private set; } = "platform default";
}

file sealed class App : Application
{
    public static string[] Args { get; set; } = [];

    private static HttpClient Http { get; set; } = new();

    public override void Initialize() => Styles.Add(new SimpleTheme());

    /// <summary>
    /// Applet parameters: defaults, then <c>YPOOL_&lt;NAME&gt;</c> environment variables, then <c>--name value</c>
    /// arguments (e.g. <c>--host games.example.com --port 11998 --tls true --web https://games.example.com/ --intl_code de</c>; <c>tls</c> when the game
    /// server has a certificate). <c>--server https://games.example.com/</c> stands for the host, the web address and whether there is encryption, and
    /// <c>--fingerprint</c> is for a server with a certificate of its own making (<see cref="CertificatePin"/>).
    /// </summary>
    private static Dictionary<string, string> Parameters()
    {
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["host"] = "127.0.0.1",
            ["port"] = "11998",
            ["room"] = "beginner_lounge",
            ["yport"] = "beginner_lounge",
            ["label"] = "Beginner Lounge",
            ["page_title"] = "Yahoo Pool",
            ["intl_code"] = "us",
            ["web_base"] = "http://127.0.0.1:5080/",
        };

        foreach (System.Collections.DictionaryEntry variable in Environment.GetEnvironmentVariables())
        {
            var key = (string)variable.Key;

            if (key.StartsWith("YPOOL_", StringComparison.Ordinal) && key is not "YPOOL_ZOOM" and not "YPOOL_DEMO")
            {
                parameters[key[6..].ToLowerInvariant()] = (string)variable.Value!;
            }
        }

        for (var i = 0; i + 1 < Args.Length; i++)
        {
            if (Args[i].StartsWith("--", StringComparison.Ordinal))
            {
                parameters[Args[i][2..]] = Args[++i];
            }
        }

        if (parameters.TryGetValue("server", out var server) && Uri.TryCreate(server, UriKind.Absolute, out var address))
        {
            parameters["host"] = address.IdnHost;
            parameters["web_base"] = address.AbsoluteUri;
            parameters.TryAdd("tls", address.Scheme == Uri.UriSchemeHttps ? "true" : "false");
        }

        if (parameters.TryGetValue("web", out var web))
        {
            parameters["web_base"] = web;
        }

        return parameters;
    }

    /// <summary>The shot recorder's Export: a save dialog, then the file. Returns where it went (null: cancelled).</summary>
    private static async Task<string?> SaveFileAsync(Window? owner, string name, byte[] data)
    {
        if (owner is null || TopLevel.GetTopLevel(owner)?.StorageProvider is not { CanSave: true } storage)
        {
            return null;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export shots",
            SuggestedFileName = name,
            DefaultExtension = "json",
            FileTypeChoices = [HostServices.ShotFiles],
            ShowOverwritePrompt = true,
        });

        if (file is null)
        {
            return null;
        }

        await using (var stream = await file.OpenWriteAsync())
        {
            await stream.WriteAsync(data);
        }

        return file.TryGetLocalPath() ?? file.Name;
    }

    /// <summary>Opens <paramref name="url"/> in the system browser.</summary>
    private static void OpenUrl(string url)
    {
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"cannot open {url}: {exception.Message}");
        }
    }

    /// <summary><c>--smooth on|off</c>, then <c>YPOOL_SMOOTH</c>, then the saved setting.</summary>
    private static bool SmoothMotionSetting(DesktopSettings saved)
    {
        string? value = null;

        for (var i = 0; i + 1 < Args.Length; i++)
        {
            if (Args[i] == "--smooth")
            {
                value = Args[i + 1];
            }
        }

        value ??= Environment.GetEnvironmentVariable("YPOOL_SMOOTH");

        return value?.ToLowerInvariant() switch
        {
            "1" or "on" or "true" or "yes" => true,
            "0" or "off" or "false" or "no" => false,
            _ => saved.SmoothMotion,
        };
    }

    /// <summary>The windows' icon: the Yahoo! logo.</summary>
    private static WindowIcon WindowIcon()
    {
        using var stream = typeof(App).Assembly.GetManifestResourceStream("YPool.Client.Desktop.Assets.ypool.png")
            ?? throw new InvalidOperationException("missing the window icon");

        return new WindowIcon(stream);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var zoom = double.TryParse(Environment.GetEnvironmentVariable("YPOOL_ZOOM"), out var z) ? z : 1;
            var windows = new AvaloniaWindowSystem { Zoom = zoom };
            Window? roomWindow = null;
            Window? recorderWindow = null;
            var icon = WindowIcon();
            windows.WindowCreated += (window, frame) =>
            {
                window.Icon = icon;

                if (frame is RoomFrame)
                {
                    roomWindow = window;
                }
                else if (frame is YPool.Client.Table.ShotRecorderFrame)
                {
                    recorderWindow = window;
                }
            };
            YahooFrame.WindowSystem = windows;
            MotionProbe.Output = Diagnostics.Log;
            Diagnostics.Log($"YPool started: .NET {Environment.Version}, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}; {Program.ChosenPresentation}; log: {Diagnostics.LogPath}");
            // Repaints are paced by the display's frames (ClientClock), not by the original's adaptive repaint timer.
            YahooContainer.AdaptiveRepaint = false;
            var settings = DesktopSettings.Load();
            ClientSettings.SmoothMotion = SmoothMotionSetting(settings);
            ClientSettings.SmoothMotionChanged += on =>
            {
                settings.SmoothMotion = on;
                settings.Save();
            };
            ClientPlatform.OpenUrl = OpenUrl;
            ClientPlatform.LoadImage = (url, loaded) => HostServices.LoadImage(Http, url, loaded);
            var sounds = new YPool.Client.Audio.SoundPlayer(new OpenAlSoundOutput());
            ClientPlatform.PlaySound = sounds.Play;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            var options = new ClientOptions();
            // Every shot at our tables, for the table window's Options (about 3.5 KB a shot; 1,000 kept).
            var shots = new ShotRecorder
            {
                Enabled = settings.ShotRecording,
                SmoothMotion = () => ClientSettings.SmoothMotion,
            };
            shots.EnabledChanged += on =>
            {
                settings.ShotRecording = on;
                settings.Save();
            };
            shots.Failed += Diagnostics.Log;
            options.ShotRecorder = shots;
            ClientPlatform.SaveFile = (name, data) => SaveFileAsync(recorderWindow ?? roomWindow, name, data);
            ClientPlatform.OpenFile = () => HostServices.OpenShotFileAsync(recorderWindow ?? roomWindow);
            var parameters = Parameters();

            if (parameters.TryGetValue("fingerprint", out var fingerprint))
            {
                if (string.Equals(fingerprint, KnownServers.Remember, StringComparison.OrdinalIgnoreCase))
                {
                    var servers = new KnownServers(DesktopSettings.KnownServersPath, Console.Error.WriteLine);
                    Http = new HttpClient(servers.Handler(new Uri(parameters["web_base"])));
                    options.Transports = new TcpTransportFactory
                    {
                        UseTls = true, CertificateValidation = servers.At(parameters["host"], int.Parse(parameters["port"], CultureInfo.InvariantCulture)),
                    };
                }
                else
                {
                    var accept = CertificatePin.Accept(fingerprint);
                    Http = new HttpClient(new SocketsHttpHandler { SslOptions = { RemoteCertificateValidationCallback = accept } });
                    options.Transports = new TcpTransportFactory { UseTls = true, CertificateValidation = accept };
                }
            }

            var applet = new RoomApplet(parameters, Http, options);
            applet.Processor.Error += exception => Console.Error.WriteLine(exception);
            YPool.Client.Table.PoolTableWindow.Register(applet);
            ClientClock.Register(applet.Tick);
            // Closing the room (its window's X, or Exit Games) ends the program, as leaving the applet's page did.
            ClientPlatform.Exit = () => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
            {
                applet.Close();
                await Task.WhenAny(applet.Left, Task.Delay(TimeSpan.FromSeconds(3)));
                desktop.Shutdown();
            });
            applet.Start();
            desktop.MainWindow = roomWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
