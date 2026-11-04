using System;
using System.IO;
using System.Linq;
using System.Threading;
using SkiaSharp;
using Xunit;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Tests;

/// <summary>
/// Live comparisons against a running server (the reference rig): opt in with <c>YPOOL_LIVE_PORT</c> (the game server's
/// port) and <c>YPOOL_LIVE_WEB</c> (the server's HTTP base URL). The room is saved as
/// <c>$YPOOL_LIVE_OUT/live_room.png</c>; set <c>YPOOL_LIVE_JAVA</c> to a screenshot of the same state taken with the
/// original applet (the frame's content at 0,0) to compare against it.
/// </summary>
[Collection("windows")]
public class LiveRoomTests(ITestOutputHelper output)
{
    private static string? EnvironmentVariable(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

    [Fact]
    public void SignedInRoomMatchesBaseline()
    {
        var port = EnvironmentVariable("YPOOL_LIVE_PORT");

        if (port is null)
        {
            Assert.Skip("set YPOOL_LIVE_PORT (and YPOOL_LIVE_WEB) to run against a live server");
        }

        PumpedContext.Run(Run);
    }

    private void Run(PumpedContext context)
    {
        using var host = new RoomTestHost(new()
        {
            ["port"] = EnvironmentVariable("YPOOL_LIVE_PORT")!,
            ["web_base"] = EnvironmentVariable("YPOOL_LIVE_WEB") ?? "http://127.0.0.1:5080/",
        });
        host.Applet.Processor.Error += exception => output.WriteLine($"error: {exception}");
        host.Applet.Start();
        host.Login.Submit(LoginMode.SignIn, EnvironmentVariable("YPOOL_LIVE_USER") ?? "alice", EnvironmentVariable("YPOOL_LIVE_PASSWORD") ?? "pw1234");
        var end = Environment.TickCount64 + int.Parse(EnvironmentVariable("YPOOL_LIVE_WAIT") ?? "4000");

        while (Environment.TickCount64 < end)
        {
            context.Pump();
            host.Applet.Tick(Environment.TickCount64);
            Thread.Sleep(15);
        }

        Assert.False(host.Login.Open, host.Login.Message);
        output.WriteLine($"connection state {host.Applet.ConnectionState}");
        using var room = host.Paint(host.Applet.Frame);
        var dir = EnvironmentVariable("YPOOL_LIVE_OUT") ?? Path.GetTempPath();
        var path = Path.Combine(dir, "live_room.png");

        using (var stream = File.Create(path))
        {
            room.Encode(stream, SKEncodedImageFormat.Png, 100);
        }

        output.WriteLine($"saved {path}");

        if (EnvironmentVariable("YPOOL_LIVE_JAVA") is { } java)
        {
            using var expected = Rendering.Load(java);
            output.WriteLine(Rendering.SaveComparison(expected, room, "live_room"));
            var differences = Rendering.Differences(expected, room).Count;
            output.WriteLine($"differences: {differences}");
            Assert.Equal(0, differences);
        }
    }

    /// <summary>
    /// After signing in, creates a table as the original applet's reference script does (Create Table at (45, 46), then
    /// the Game Options dialog's Start at (484, 483) with its defaults) and compares the table window with
    /// <c>YPOOL_LIVE_JAVA_TABLE</c> (its top strip message given by <c>YPOOL_LIVE_TABLE_MESSAGE</c>).
    /// </summary>
    [Fact]
    public void NewTableMatchesBaseline()
    {
        if (EnvironmentVariable("YPOOL_LIVE_PORT") is null)
        {
            Assert.Skip("set YPOOL_LIVE_PORT (and YPOOL_LIVE_WEB) to run against a live server");
        }

        PumpedContext.Run(RunTable);
    }

    private void RunTable(PumpedContext context)
    {
        using var host = new RoomTestHost(new()
        {
            ["port"] = EnvironmentVariable("YPOOL_LIVE_PORT")!,
            ["web_base"] = EnvironmentVariable("YPOOL_LIVE_WEB") ?? "http://127.0.0.1:5080/",
        });
        PoolTableWindow.Register(host.Applet);
        host.Applet.Processor.Error += exception => output.WriteLine($"error: {exception}");
        host.Applet.Start();
        host.Login.Submit(LoginMode.SignIn, EnvironmentVariable("YPOOL_LIVE_USER") ?? "alice", EnvironmentVariable("YPOOL_LIVE_PASSWORD") ?? "pw1234");

        void Wait(int milliseconds)
        {
            var end = Environment.TickCount64 + milliseconds;

            while (Environment.TickCount64 < end)
            {
                context.Pump();
                host.Applet.Tick(Environment.TickCount64);
                Thread.Sleep(15);
            }

            // The screen repaints (laying out new dialogs, as the original canvas does when it paints).
            host.Paint(host.Applet.Frame, 0).Dispose();
        }

        Wait(4000);

        if (EnvironmentVariable("YPOOL_LIVE_TABLE_MESSAGE") is { } message)
        {
            PoolTopMessageOverlay.NextMessageIndex = Array.IndexOf(PoolTopMessageOverlay.Messages, message);
        }

        var room = host.Applet.Frame.Container!;
        long when = 100000;

        void Click(int x, int y)
        {
            room.DispatchEvent(new MouseEvent(room, when += 1000, MouseEventKind.Down, x, y));
            room.DispatchEvent(new MouseEvent(room, when += 1000, MouseEventKind.Up, x, y));
        }

        Click(45, 46);
        Wait(1500);
        Click(484, 483);
        Wait(4000);
        var window = host.Applet.Tables.OfType<RoomTable>().Select(roomTable => roomTable.YahooTable).OfType<PoolTableWindow>().Single();
        var frame = window.Listeners.OfType<TableTitle>().Single().Frame!;
        output.WriteLine($"title: {frame.Title}");
        using var table = host.Paint(frame);
        var path = Path.Combine(EnvironmentVariable("YPOOL_LIVE_OUT") ?? Path.GetTempPath(), "live_table.png");

        using (var stream = File.Create(path))
        {
            table.Encode(stream, SKEncodedImageFormat.Png, 100);
        }

        output.WriteLine($"saved {path}");

        if (EnvironmentVariable("YPOOL_LIVE_JAVA_TABLE") is { } java)
        {
            using var expected = Rendering.Load(java);
            output.WriteLine(Rendering.SaveComparison(expected, table, "live_table"));
            var differences = Rendering.Differences(expected, table);
            output.WriteLine($"differences: {differences.Count}{(differences.Count > 0 ? $" bbox x {differences.Min(pixel => pixel.X)}-{differences.Max(pixel => pixel.X)} y {differences.Min(pixel => pixel.Y)}-{differences.Max(pixel => pixel.Y)}" : "")}");
            Assert.Empty(differences);
        }

        host.Applet.LeaveTable(window.Number);
        Wait(500);
    }
}
