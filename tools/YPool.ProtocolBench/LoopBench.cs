using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using YPool.Client.Core.Room;
using YPool.Server.Rooms;

namespace YPool.ProtocolBench;

/// <summary>
/// The game loop's work alone, on one thread with nothing else running: real clients (which encode what they send)
/// wired straight to the server's sessions, with the server's messages delivered back only while setting up. What is
/// timed is everything the server does with a client's bytes (decoding, the game logic, building and queuing what it
/// sends, to links that copy it as a connection would), so it compares protocols on the server's CPU alone. It only
/// uses APIs both the legacy and the new code have (build with LEGACY_PROTOCOL for the legacy links).
/// </summary>
internal static class LoopBench
{
    private sealed class Scheduler : IGameScheduler
    {
        private readonly Queue<Action> _work = new();

        public void Post(Action work) => _work.Enqueue(work);

        public void RunPending()
        {
            while (_work.TryDequeue(out var work))
            {
                work();
            }
        }
    }

    /// <summary>What a connection does with a message: copies it into its outgoing buffer.</summary>
    private sealed class Link(Client client) : IClientLink
    {
        private byte[] _buffer = new byte[64 * 1024];
        private int _length;

        public string RemoteAddress => "127.0.0.1";

        public long Bytes { get; private set; }

#if LEGACY_PROTOCOL
        public void Send(ReadOnlyMemory<byte> message) => Copy(message.Span);
#else
        public void Send(ReadOnlySpan<byte> message) => Copy(message);
#endif

        private void Copy(ReadOnlySpan<byte> message)
        {
            if (_length + message.Length > _buffer.Length)
            {
                _length = 0;
            }

            message.CopyTo(_buffer.AsSpan(_length));
            _length += message.Length;
            Bytes += message.Length;

            if (client.Delivering)
            {
                client.Inbox.Enqueue(message.ToArray());
            }
        }

        public void Close()
        {
        }
    }

    private sealed class Client
    {
        public bool Delivering = true;
        public readonly Queue<byte[]> Inbox = new();
        public readonly Queue<byte[]> Outbox = new();
        public RoomClient Room = null!;
        public ClientSession Session = null!;
        public Link Link = null!;
    }

    public static void Run(int tables, int watchers, int rounds)
    {
        var perTable = 2 + watchers;
        var scheduler = new Scheduler();
        var clock = new ManualClock();
        var lobby = new Lobby(scheduler, new BenchPersistence(), clock, new ServerOptions(), NullLogger<Lobby>.Instance);
        lobby.LoadRooms(new BenchPersistence().LoadRoomsAsync().Result);
        var clients = new List<Client>();
        long now = 0;
        var serverTicks = 0L;
        var physicsTicks = 0L;
        var messageCount = 0L;
        var serverAllocated = 0L;

        // Hands every queued client message to the server (timed), and the server's back to the clients.
        void Pump(bool time)
        {
            bool moved;

            do
            {
                moved = false;

                foreach (var client in clients)
                {
                    while (client.Outbox.TryDequeue(out var message))
                    {
                        var start = Stopwatch.GetTimestamp();
                        var allocated = GC.GetAllocatedBytesForCurrentThread();
                        client.Session.Receive(message);
                        scheduler.RunPending();

                        if (time)
                        {
                            serverTicks += Stopwatch.GetTimestamp() - start;
                            serverAllocated += GC.GetAllocatedBytesForCurrentThread() - allocated;
                            messageCount++;
                        }

                        moved = true;
                    }

                    while (client.Inbox.TryDequeue(out var message))
                    {
                        client.Room.Receive(message);
                        moved = true;
                    }
                }
            }
            while (moved);
        }

        void Step(bool time)
        {
            now += 15;
            clock.Now = now;
            var start = Stopwatch.GetTimestamp();
            lobby.Tick();
            scheduler.RunPending();

            if (time)
            {
                physicsTicks += Stopwatch.GetTimestamp() - start;
            }

            Pump(time);

            foreach (var client in clients)
            {
                client.Room.Tick(now);
            }

            Pump(time);
        }

        void Report(string phase, long bytes)
        {
            var messages = Stopwatch.GetElapsedTime(0, serverTicks);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {phase} | {messages.TotalMilliseconds:F1} | {messageCount} | {messages.TotalNanoseconds / Math.Max(messageCount, 1):F0} | {Stopwatch.GetElapsedTime(0, physicsTicks).TotalMilliseconds:F1} | {serverAllocated / 1048576.0:F1} | {bytes / 1024.0:F1} |"));
            serverTicks = 0;
            physicsTicks = 0;
            messageCount = 0;
            serverAllocated = 0;
        }

        long BytesOut() => clients.Sum(client => client.Link.Bytes);

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"loop only: {tables} tables, {perTable} players each, {rounds} aim rounds"));
        Console.WriteLine("| phase | messages ms | messages | ns a message | physics ticks ms | MB allocated | KB queued to clients |");
        Console.WriteLine("|---|---:|---:|---:|---:|---:|---:|");

        // Entering: everyone logs in, one after another (each is told about everyone before them).
        for (var i = 0; i < tables * perTable; i++)
        {
            var client = new Client();
            client.Room = new RoomClient("bench", GameCredentials.For($"p{i:D4}", "t"), client.Outbox.Enqueue, new ClientOptions { AimUpdateSeconds = 0, NextRandom = _ => 0 });
            client.Link = new Link(client);
            client.Session = lobby.OpenSession("bench", _ => client.Link)!;
            clients.Add(client);
            Pump(time: true);
        }

        Report("enter room", BytesOut());
        var before = BytesOut();

        // The tables (not timed: it is the same in both).
        for (var table = 0; table < tables; table++)
        {
            clients[table * perTable].Room.CreateTable(new TableOptions { Rated = false });
            Pump(time: false);
        }

        PoolTableClient At(int table, int member) => clients[table * perTable + member].Room.Tables.First(info => info?.Client is not null)!.Client!;

        for (var table = 0; table < tables; table++)
        {
            var number = At(table, 0).Number;
            At(table, 0).Sit(0);
            clients[table * perTable + 1].Room.JoinAndSit(number, 1);

            for (var watcher = 0; watcher < watchers; watcher++)
            {
                clients[table * perTable + 2 + watcher].Room.JoinTable(number);
            }

            Pump(time: false);
        }

        for (var i = 0; i < 10; i++)
        {
            Step(time: false);
        }

        for (var table = 0; table < tables; table++)
        {
            At(table, 0).StartGame();
            At(table, 1).StartGame();
        }

        Pump(time: false);

        for (var i = 0; i < 10; i++)
        {
            Step(time: false);
        }

        var shooters = Enumerable.Range(0, tables).Select(table => At(table, 0).IsMyTurn ? At(table, 0) : At(table, 1)).ToList();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"(set up: {shooters.Count(shooter => shooter.IsMyTurn)} shooters aiming; {(BytesOut() - before) / 1024.0:F1} KB)"));

        // Aiming and chatting, with the server's messages no longer delivered (so only the server's work is in it).
        foreach (var client in clients)
        {
            client.Delivering = false;
        }

        before = BytesOut();
        serverTicks = 0;
        physicsTicks = 0;
        messageCount = 0;
        serverAllocated = 0;

        for (var round = 1; round <= rounds; round++)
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

            Step(time: true);
        }

        Report("aim and chat", BytesOut() - before);
    }

    private sealed class ManualClock : TimeProvider
    {
        public long Now { get; set; }

        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 11, 6, 12, 0, 0, TimeSpan.Zero).AddMilliseconds(Now);
    }
}
