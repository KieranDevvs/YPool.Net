using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using YPool.Client.Core.Room;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Server;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// Room applets (headless windows) against the real game server over TCP, with its accounts in memory. Tick the
/// applets with <see cref="TickUntil"/> from inside <see cref="PumpedContext.Run"/>.
/// </summary>
internal sealed class LiveRoom : IAsyncDisposable
{
    private static readonly HttpClient DefaultHttp = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<RoomApplet> _applets = [];
    private GameServerService _server = null!;

    private LiveRoom()
    {
    }

    public FakePersistence Database { get; } = new();

    public int Port => _server.BoundPort;

    public static async Task<LiveRoom> StartAsync(params (string Name, string Token)[] accounts)
    {
        var room = new LiveRoom();

        foreach (var (name, token) in accounts)
        {
            room.Database.Add(name, account => account.Token = token);
        }

        var options = Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" });
        room._server = new GameServerService(room.Database, options, TimeProvider.System, NullLoggerFactory.Instance);
        await room._server.StartAsync(CancellationToken.None);
        YahooFrame.WindowSystem = new HeadlessWindowSystem();

        return room;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var applet in _applets)
        {
            applet.CloseRoom();
        }

        YahooFrame.WindowSystem = null;
        await _server.StopAsync(CancellationToken.None);
    }

    /// <summary>
    /// A room applet on this server. With <paramref name="name"/> and <paramref name="token"/> it signs in from its
    /// parameters; without, it prompts on <paramref name="login"/>.
    /// </summary>
    public RoomApplet Start(string? name, string? token, FakeLoginView? login = null, HttpClient? http = null,
        IReadOnlyDictionary<string, string>? parameters = null)
    {
        var appletParameters = new Dictionary<string, string>
        {
            ["host"] = "127.0.0.1",
            ["port"] = Port.ToString(CultureInfo.InvariantCulture),
            ["room"] = "beginner_lounge",
            ["yport"] = "beginner_lounge",
            ["label"] = "Beginner Lounge",
            ["page_title"] = "Yahoo Pool",

            // The original's page had help, and the buttons for it.
            ["intl_host"] = "help.example",
            ["help_url"] = "help.html",
        };

        if (name is not null)
        {
            appletParameters["cookie"] = $"id={name}";
        }

        if (token is not null)
        {
            appletParameters["ycookie"] = token;
        }

        foreach (var (key, value) in parameters ?? new Dictionary<string, string>())
        {
            appletParameters[key] = value;
        }

        login ??= new FakeLoginView();
        var applet = new RoomApplet(appletParameters, http ?? DefaultHttp) { LoginViewFactory = (_, _) => login };
        PoolTableWindow.Register(applet);
        applet.Start();
        _applets.Add(applet);

        return applet;
    }

    /// <summary>Signs <paramref name="name"/> in and waits until they're in the room.</summary>
    public RoomApplet SignIn(PumpedContext context, string name, string token)
    {
        var applet = Start(name, token);
        TickUntil(context, () => applet.MyId == name, $"{name} in the room");
        // The preferences the server sends at login have arrived by now.
        TickFor(context, 100);

        return applet;
    }

    /// <summary><paramref name="applet"/> creates an unrated table and waits for its window.</summary>
    public PoolTableWindow OpenTable(PumpedContext context, RoomApplet applet, bool training = false)
    {
        applet.MakeTable(new TableOptions { Rated = false, Training = training });
        TickUntil(context, () => WindowOf(applet) is not null, "the table window");

        return WindowOf(applet)!;
    }

    public static PoolTableWindow? WindowOf(RoomApplet applet) =>
        applet.Tables.OfType<RoomTable>().Select(table => table.Window).OfType<PoolTableWindow>().FirstOrDefault();

    /// <summary>Pumps the context and ticks every applet every 15 ms, as the client clock does, until <paramref name="done"/>.</summary>
    public void TickUntil(PumpedContext context, Func<bool> done, string what, int timeoutMilliseconds = 10_000)
    {
        var end = _clock.ElapsedMilliseconds + timeoutMilliseconds;

        while (true)
        {
            context.Pump();

            foreach (var applet in _applets)
            {
                applet.Tick(ClientTime.NowMilliseconds);
            }

            if (done())
            {
                return;
            }

            if (_clock.ElapsedMilliseconds > end)
            {
                throw new TimeoutException($"not reached: {what}");
            }

            Thread.Sleep(15);
        }
    }

    public void TickFor(PumpedContext context, int milliseconds)
    {
        var end = _clock.ElapsedMilliseconds + milliseconds;
        TickUntil(context, () => _clock.ElapsedMilliseconds >= end, "wait", milliseconds + 1000);
    }
}
