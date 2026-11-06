using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using YPool.Client.Core;
using YPool.Client.Core.Room;
using YPool.ProtocolBench;
using YPool.Server;
using YPool.Server.Rooms;

// The game protocol end to end: the real server on a loopback port, the real client library, one room full of
// tables. Reports, for each phase, the time the server's game loop was busy (the one thread all game state runs on,
// so what bounds a server), the process's CPU time (server and clients both), the bytes each way and the allocations.
//
//   dotnet run -c Release --project tools/YPool.ProtocolBench -- [tables] [watchers per table] [aim updates] [room chats]

//   dotnet run -c Release --project tools/YPool.ProtocolBench -- loop [tables] [watchers per table] [aim updates]
//     the server's work alone, on one thread (see LoopBench)

if (args.Length > 0 && args[0] == "codec")
{
    CodecBench.Run(args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 5_000_000);

    return;
}

if (args.Length > 0 && args[0] == "loop")
{
    LoopBench.Run(args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 150, args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 2,
        args.Length > 3 ? int.Parse(args[3], CultureInfo.InvariantCulture) : 300);

    return;
}

var tables = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 50;
var watchers = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 2;
var aims = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 300;
var roomChats = args.Length > 3 ? int.Parse(args[3], CultureInfo.InvariantCulture) : 100;
var perTable = 2 + watchers;
var clientCount = tables * perTable;

var server = new GameServerService(new BenchPersistence(), Options.Create(new ServerOptions { Port = 0, BindAddress = "127.0.0.1" }), TimeProvider.System,
    NullLoggerFactory.Instance);
await server.StartAsync(CancellationToken.None);
server.Loop!.MeasureBusyTime = true;
var transports = new CountingTransportFactory();
var clock = Stopwatch.StartNew();
var clients = new List<GameClient>(clientCount);
var measurements = new List<Measurement>();

void Pump()
{
    var now = clock.ElapsedMilliseconds;
    var start = Stopwatch.GetTimestamp();

    foreach (var client in clients)
    {
        client.Poll(now);
    }

    Measurement.ClientTimestamps += Stopwatch.GetTimestamp() - start;
}

void PumpUntil(string what, Func<bool> done, int timeoutSeconds = 120)
{
    var limit = clock.Elapsed + TimeSpan.FromSeconds(timeoutSeconds);

    while (!done())
    {
        if (clock.Elapsed > limit)
        {
            throw new TimeoutException($"{what} didn't finish within {timeoutSeconds} s");
        }

        Pump();
        Thread.Yield();
    }
}

Measurement Start(string phase) => new(phase, server.Loop!, transports);

Console.WriteLine(FormattableString.Invariant($"{tables} tables, {perTable} players each ({clientCount} clients), {aims} aim updates per table, {roomChats} room chats"));

// Warm up the code paths (JIT) on a few clients of their own, then drop them.
var warmup = Start("warm-up");

for (var i = 0; i < 8; i++)
{
    clients.Add(await GameClient.ConnectAsync(transports, "127.0.0.1", server.BoundPort, "bench", GameCredentials.For($"warm{i}", "t"),
        new ClientOptions { AimUpdateSeconds = 0, NextRandom = _ => 0 }));
}

PumpUntil("warm-up", () => clients.All(client => client.Room.State == RoomState.InRoom));

for (var i = 0; i < 50; i++)
{
    clients[i % clients.Count].Room.SendChat($"warm {i}");
    Pump();
}

foreach (var client in clients)
{
    await client.ExitAsync();
}

clients.Clear();
warmup.Stop();

// 1. Everyone enters the room: each newcomer is told about everyone already there, and everyone about them.
var join = Start("enter room");
var connecting = Enumerable.Range(0, clientCount).Select(number => GameClient.ConnectAsync(transports, "127.0.0.1", server.BoundPort, "bench",
    GameCredentials.For($"p{number:D4}", "t"), new ClientOptions { AimUpdateSeconds = 0, NextRandom = _ => 0 })).ToList();

foreach (var task in connecting)
{
    clients.Add(await task);
}

PumpUntil("entering", () => clients.All(client => client.Room.State == RoomState.InRoom && client.Room.Players.Count == clientCount));
measurements.Add(join.Stop());

// 2. The tables: each host opens one, a second player sits opposite, the rest watch; then the game starts.
var setup = Start("open tables, sit, start");
var hosts = Enumerable.Range(0, tables).Select(table => clients[table * perTable]).ToList();
var hostTables = new PoolTableClient?[tables];

for (var table = 0; table < tables; table++)
{
    var index = table;
    hosts[table].Room.JoinedTable += joined => hostTables[index] ??= joined;
    hosts[table].Room.CreateTable(new TableOptions { Rated = false });
}

PumpUntil("opening", () => hostTables.All(table => table is not null));

for (var table = 0; table < tables; table++)
{
    var number = hostTables[table]!.Number;
    hostTables[table]!.Sit(0);
    clients[table * perTable + 1].Room.JoinAndSit(number, 1);

    for (var watcher = 0; watcher < watchers; watcher++)
    {
        clients[table * perTable + 2 + watcher].Room.JoinTable(number);
    }
}

PoolTableClient At(int table, int seat) => clients[table * perTable + seat].Room.Tables[hostTables[table]!.Number]!.Client!;

PumpUntil("sitting", () => Enumerable.Range(0, tables).All(table =>
    Enumerable.Range(0, perTable).All(member => clients[table * perTable + member].Room.Tables[hostTables[table]!.Number]?.Client is { } client
        && client.Seats.All(seat => seat is not null) && (member > 1 || client.CanStart))));

for (var table = 0; table < tables; table++)
{
    At(table, 0).StartGame();
    At(table, 1).StartGame();
}

PumpUntil("starting", () => Enumerable.Range(0, tables).All(table => Enumerable.Range(0, perTable).All(member => At(table, member).IsRunning)));
measurements.Add(setup.Stop());

// 2b. A second with nothing to relay: the cost of the tables' 15 ms physics ticks on their own.
var idle = Start("idle second (ticks only)");
var idleEnd = clock.Elapsed + TimeSpan.FromSeconds(1);

while (clock.Elapsed < idleEnd)
{
    Pump();
    Thread.Sleep(1);
}

measurements.Add(idle.Stop());

// 3. Play: the shooters aim (one cue update per round, relayed to the table), the tables chat, and the room chats.
var play = Start("aim and chat");
var tableChats = 0;
var roomChatsSeen = 0;

foreach (var client in clients)
{
    client.Room.Chat += (_, _) => roomChatsSeen++;
}

for (var table = 0; table < tables; table++)
{
    for (var member = 0; member < perTable; member++)
    {
        At(table, member).Chat += (_, _) => tableChats++;
    }
}

var shooters = Enumerable.Range(0, tables).Select(table => At(table, 0).IsMyTurn ? At(table, 0) : At(table, 1)).ToList();

for (var round = 1; round <= aims; round++)
{
    foreach (var shooter in shooters)
    {
        shooter.SetCue(new YPool.Client.Core.Room.CueState { TipX = round << 16, TipY = 200 << 16, OffsetX = -(30 << 16), OffsetY = 5 << 16, Power = round % 120 });
        shooter.SetEnglish(new YPool.Client.Core.Room.EnglishState { X = (round % 7) << 14, Y = -(round % 5) << 14 });
    }

    if (round % 10 == 0)
    {
        for (var table = 0; table < tables; table++)
        {
            At(table, 2 % perTable).SendChat($"round {round} at table {table}");
        }
    }

    if (round <= roomChats)
    {
        clients[round * 7 % clientCount].Room.SendChat($"room chat {round}");
    }

    Pump();
}

var expectedTableChats = aims / 10 * tables * perTable;
var expectedRoomChats = Math.Min(roomChats, aims) * clientCount;
PumpUntil("playing", () => tableChats == expectedTableChats && roomChatsSeen == expectedRoomChats
    && Enumerable.Range(0, tables).All(table => Enumerable.Range(0, perTable).All(member => At(table, member) == shooters[table] || At(table, member).RemoteCue.TipX == aims << 16)));
measurements.Add(play.Stop());

foreach (var client in clients)
{
    await client.ExitAsync();
}

await server.StopAsync(CancellationToken.None);
server.Dispose();

Console.WriteLine();
Console.WriteLine("| phase | wall ms | loop busy ms | loop items | process CPU ms | client polls ms | KB to clients | KB to server | MB allocated |");
Console.WriteLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|");

foreach (var measurement in measurements)
{
    Console.WriteLine(measurement);
}
