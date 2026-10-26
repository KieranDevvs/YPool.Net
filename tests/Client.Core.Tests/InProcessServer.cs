using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using YPool.Client.Core.Room;
using YPool.Server.Rooms;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// The real C# server (Lobby, rooms, tables, physics) in-process with C# clients wired straight to its sessions,
/// all on one simulated clock: each <see cref="Step"/> is one 15 ms server tick and one client poll.
/// </summary>
internal sealed class InProcessServer
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
    private readonly ManualScheduler _scheduler = new();
    private readonly List<Connection> _connections = [];

    public InProcessServer()
    {
        Lobby = new Lobby(_scheduler, Database, _clock, new ServerOptions(), NullLogger<Lobby>.Instance);
        Lobby.LoadRooms(Database.RoomRows);
    }

    public FakePersistence Database { get; } = new();

    public Lobby Lobby { get; }

    /// <summary>One-way network delay, each direction (a shooter's own simulation runs ahead of the server's).</summary>
    public long LatencyMilliseconds { get; init; } = 45;

    /// <summary>Client time: milliseconds since the start.</summary>
    public long NowMilliseconds { get; private set; }

    public sealed class Connection
    {
        internal readonly Queue<(long DueMs, byte[] Message)> ToServer = new();
        internal readonly Queue<(long DueMs, byte[] Message)> ToClient = new();
        internal int Forwarded;

        public required RoomClient Room { get; init; }
        public required FakeLink Link { get; init; }
        public required ClientSession Session { get; init; }

        /// <summary>Everything this client sent, with the client time.</summary>
        public List<(long TimeMs, byte[] Message)> Sent { get; } = [];

        /// <summary>Table commands this client sent to <paramref name="table"/> (the byte after <c>'+' table</c>).</summary>
        public IEnumerable<(long TimeMs, byte[] Message)> TableCommands(int table, int command) =>
            Sent.Where(sentMessage => sentMessage.Message.Length >= 3 && sentMessage.Message[0] == '+' && sentMessage.Message[1] == table && sentMessage.Message[2] == (byte)command);

        /// <summary>Table messages the server sent this client (<c>'=' table command …</c>).</summary>
        public IEnumerable<byte[]> Received(int table, int command) => Link.Sent.Where(message =>
            message.Length >= 3 && message[0] == '=' && message[1] == table && message[2] == (byte)command);
    }

    public Connection Connect(string name, string room = "beginner_lounge", ClientOptions? options = null)
    {
        if (!Database.Accounts.ContainsKey(name))
        {
            Database.Add(name, account => account.Token = $"tok-{name}");
        }

        Connection? connection = null;
        var roomClient = new RoomClient(room, GameCredentials.For(name, $"tok-{name}"), message =>
        {
            connection!.Sent.Add((NowMilliseconds, message));
            connection.ToServer.Enqueue((NowMilliseconds + LatencyMilliseconds, message));
        }, options ?? new ClientOptions { NextRandom = _ => 0 });
        var link = new FakeLink();
        var session = Lobby.OpenSession(room, _ => link) ?? throw new InvalidOperationException(room);
        connection = new Connection { Room = roomClient, Link = link, Session = session };
        _connections.Add(connection);
        Pump();
        RunUntil(() => roomClient.State == RoomState.InRoom, 2_000);

        return connection;
    }

    /// <summary>One 15 ms step: server tick, then deliveries both ways, then the clients' timers.</summary>
    public void Step()
    {
        _clock.Advance(TimeSpan.FromMilliseconds(15));
        NowMilliseconds += 15;
        Pump();
        Lobby.Tick();
        _scheduler.RunPending();
        Pump();

        foreach (var connection in _connections)
        {
            connection.Room.Tick(NowMilliseconds);
        }

        Pump();
    }

    private void Pump()
    {
        bool moved;

        do
        {
            moved = false;

            foreach (var connection in _connections)
            {
                while (connection.ToServer.TryPeek(out var up) && up.DueMs <= NowMilliseconds)
                {
                    connection.ToServer.Dequeue();

                    if (!connection.Session.IsClosed)
                    {
                        connection.Session.Receive(up.Message);
                    }

                    _scheduler.RunPending();
                    moved = true;
                }

                while (connection.Forwarded < connection.Link.Sent.Count)
                {
                    connection.ToClient.Enqueue((NowMilliseconds + LatencyMilliseconds, connection.Link.Sent[connection.Forwarded++]));
                }

                connection.Room.SetTime(NowMilliseconds);

                while (connection.ToClient.TryPeek(out var down) && down.DueMs <= NowMilliseconds)
                {
                    connection.ToClient.Dequeue();
                    connection.Room.Receive(down.Message);
                    moved = true;
                }
            }
        }
        while (moved);
    }

    /// <summary>Steps until <paramref name="done"/> holds; fails after <paramref name="limitMilliseconds"/>.</summary>
    public void RunUntil(Func<bool> done, long limitMilliseconds)
    {
        var end = NowMilliseconds + limitMilliseconds;

        while (!done())
        {
            if (NowMilliseconds >= end)
            {
                throw new TimeoutException($"condition not reached within {limitMilliseconds} ms");
            }

            Step();
        }
    }

    public void RunFor(long milliseconds)
    {
        var end = NowMilliseconds + milliseconds;

        while (NowMilliseconds < end)
        {
            Step();
        }
    }
}
