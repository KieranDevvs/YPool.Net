using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Common.Protocol;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Tests;

/// <summary>
/// The real server and real room applets (headless windows) in one thread, on one simulated clock: a wait of minutes takes no time, and
/// the same steps give the same game. Make it inside the test, and dispose of it there.
/// </summary>
internal sealed class SimulatedRoom : IDisposable, ITransportFactory
{
    private const string Name = "beginner_lounge";
    private static readonly HttpClient Http = new();

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
    private readonly ManualScheduler _scheduler = new();
    private readonly PumpedContext _context = new();
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
    private readonly List<RoomApplet> _applets = [];
    private Exception? _error;

    public SimulatedRoom()
    {
        SynchronizationContext.SetSynchronizationContext(_context);
        ClientTime.Simulated = () => Now;
        YahooFrame.WindowSystem = Windows;
        Lobby = new Lobby(_scheduler, Database, _clock, new ServerOptions(), NullLogger<Lobby>.Instance) { Drawn = new Random(0x9BA11).Next };
        Lobby.LoadRooms(Database.RoomRows);
    }

    public FakePersistence Database { get; } = new();

    public Lobby Lobby { get; }

    public HeadlessWindowSystem Windows { get; } = new();

    /// <summary>Milliseconds since the start.</summary>
    public long Now { get; private set; }

    /// <summary>How long bytes are on their way, in milliseconds.</summary>
    public long Latency { get; set; } = 45;

    /// <summary>The login window of each screen.</summary>
    public Dictionary<RoomApplet, FakeLoginView> Logins { get; } = [];

    /// <summary>The screens whose page isn't shown and has stopped: their clock doesn't tick. What reaches the browser still does.</summary>
    public HashSet<RoomApplet> Asleep { get; } = [];

    /// <summary>The server can't be reached: whoever tries to connect is told so.</summary>
    public bool IsUnreachable { get; set; }

    /// <summary>The version of the game protocol the server speaks, if not ours.</summary>
    public byte ServerVersion { get; set; } = GameProtocol.Version;

    /// <summary>The connections, in the order they were made.</summary>
    public List<SimulatedTransport> Connections { get; } = [];

    /// <summary>When somebody tried to connect.</summary>
    public List<long> Attempts { get; } = [];

    /// <summary>The tables on the server.</summary>
    public RoomTables Tables => Lobby.FindRoom(Name)!.Tables;

    /// <summary>Called after every step: tests watch what is drawn.</summary>
    public Action? Stepped { get; set; }

    ValueTask<ITransport> ITransportFactory.ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        Attempts.Add(Now);

        if (IsUnreachable)
        {
            throw new IOException("no way to the server");
        }

        var connection = new SimulatedTransport(this);
        Connections.Add(connection);

        return ValueTask.FromResult<ITransport>(connection);
    }

    public void Dispose()
    {
        foreach (var applet in _applets)
        {
            applet.CloseRoom();
        }

        Settle();
        ClientTime.Simulated = null;
        YahooFrame.WindowSystem = null;
        SynchronizationContext.SetSynchronizationContext(_previousContext);
        ThrowError();
    }

    /// <summary>A room applet that signs <paramref name="name"/> in, whose account is made if there is none. It isn't in the room yet.</summary>
    /// <param name="name">The player.</param>
    /// <param name="shots">Records their shots.</param>
    /// <param name="parameters">Applet parameters besides the usual ones.</param>
    public RoomApplet Start(string name, ShotRecorder? shots = null, params (string Key, string Value)[] parameters)
    {
        if (!Database.Accounts.ContainsKey(name))
        {
            Database.Add(name, account => account.Token = $"tok-{name}");
        }

        var all = new Dictionary<string, string>
        {
            ["host"] = "127.0.0.1",
            ["port"] = "1",
            ["room"] = Name,
            ["yport"] = Name,
            ["label"] = "Beginner Lounge",
            ["page_title"] = "Yahoo Pool",
            ["cookie"] = $"id={name}",
            ["ycookie"] = Database.Accounts[name].Token,
        };

        foreach (var (key, value) in parameters)
        {
            all[key] = value;
        }

        var login = new FakeLoginView();
        var applet = new RoomApplet(all, Http, new ClientOptions { Transports = this, ShotRecorder = shots }) { LoginViewFactory = (_, _) => login };
        Logins[applet] = login;
        applet.Processor.Error += exception => _error ??= exception;
        PoolTableWindow.Register(applet);
        applet.Start();
        _applets.Add(applet);

        return applet;
    }

    /// <summary>The same, and waits until they are in the room and have their preferences.</summary>
    /// <param name="name">The player.</param>
    /// <param name="shots">Records their shots.</param>
    /// <param name="parameters">Applet parameters besides the usual ones.</param>
    public RoomApplet Enter(string name, ShotRecorder? shots = null, params (string Key, string Value)[] parameters)
    {
        var applet = Start(name, shots, parameters);
        RunUntil(() => applet.MyId == name, $"{name} in the room");
        RunFor(150);

        return applet;
    }

    /// <summary>The window of the table <paramref name="applet"/> is at.</summary>
    public static PoolTableWindow? WindowOf(RoomApplet applet) => WindowsOf(applet).FirstOrDefault();

    public static IEnumerable<PoolTableWindow> WindowsOf(RoomApplet applet) =>
        applet.Tables.OfType<RoomTable>().Select(table => table.Window).OfType<PoolTableWindow>();

    /// <summary><paramref name="milliseconds"/> go by: the news arrives, the server's tables tick, then the applets do, and draw.</summary>
    public void Step(int milliseconds = 15)
    {
        Now += milliseconds;
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        Settle();
        Lobby.Tick();
        Settle();

        foreach (var applet in _applets.Where(applet => !Asleep.Contains(applet)))
        {
            applet.Tick(Now);
        }

        FrameClock.RaiseFrame(Now);
        Settle();
        Stepped?.Invoke();
        ThrowError();
    }

    public void RunUntil(Func<bool> done, string what, long limit = 10_000)
    {
        var end = Now + limit;

        while (!done())
        {
            if (Now >= end)
            {
                throw new TimeoutException($"not reached: {what}");
            }

            Step();
        }
    }

    public void RunFor(long milliseconds)
    {
        var end = Now + milliseconds;

        while (Now < end)
        {
            Step();
        }
    }

    /// <summary>Time goes by in strides, with nothing moving on any table.</summary>
    public void Wait(int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            Step(1000);
        }

        RunFor(150);
    }

    /// <summary>Everything that needs no time happens.</summary>
    private void Settle()
    {
        bool hasMoved;

        do
        {
            _context.Pump();
            _scheduler.RunPending();
            hasMoved = false;

            foreach (var connection in Connections)
            {
                hasMoved |= connection.Deliver();
            }
        }
        while (hasMoved);
    }

    private void ThrowError()
    {
        if (_error is { } error)
        {
            _error = null;
            ExceptionDispatchInfo.Throw(error);
        }
    }
}
