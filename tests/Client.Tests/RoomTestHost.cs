using System;
using System.Collections.Generic;
using System.Net.Http;
using SkiaSharp;
using YPool.Client.Room;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>A room applet with headless windows (no server unless the test connects one).</summary>
internal sealed class RoomTestHost : IDisposable
{
    private static readonly HttpClient Http = new();

    /// <param name="parameters">Applet parameters added to (or replacing) the defaults (a room on 127.0.0.1).</param>
    /// <param name="create">Makes the applet (default: a plain <see cref="RoomApplet"/>), e.g. a subclass that records calls.</param>
    public RoomTestHost(Dictionary<string, string>? parameters = null, Func<Dictionary<string, string>, HttpClient, RoomApplet>? create = null)
    {
        Windows = new HeadlessWindowSystem();
        YahooFrame.WindowSystem = Windows;
        var appletParameters = new Dictionary<string, string>
        {
            ["host"] = "127.0.0.1",
            ["port"] = "1",
            ["room"] = "beginner_lounge",
            ["yport"] = "beginner_lounge",
            ["label"] = "Beginner Lounge",
            ["page_title"] = "Yahoo Pool",
        };

        foreach (var (key, value) in parameters ?? [])
        {
            appletParameters[key] = value;
        }

        Applet = create?.Invoke(appletParameters, Http) ?? new RoomApplet(appletParameters, Http);
        Applet.LoginViewFactory = (_, _) => Login;
    }

    public HeadlessWindowSystem Windows { get; }

    public RoomApplet Applet { get; }

    public FakeLoginView Login { get; } = new();

    public SKBitmap Paint(YahooFrame frame, long milliseconds = 60)
    {
        for (long elapsed = 0; elapsed < milliseconds; elapsed += 15)
        {
            Applet.Tick(Environment.TickCount64 + elapsed);
        }

        using var image = frame.Surface.Paint()!;
        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);

        return bitmap;
    }

    public void Dispose()
    {
        Applet.CloseRoom();
        YahooFrame.WindowSystem = null;
    }
}
