using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using YPool.Client.Core.Room;
using YPool.Common.Numerics;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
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
        Lobby = new Lobby(_scheduler, Database, _clock, new ServerOptions(), NullLogger<Lobby>.Instance) { MathRandom = new Lcg48Random(0x9BA11).NextDouble };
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
        internal long ClosedDueMilliseconds = -1;
        internal bool CloseDelivered;

        public required RoomClient Room { get; init; }
        public required FakeLink Link { get; init; }
        public required ClientSession Session { get; init; }

        /// <summary>Everything this client sent, with the client time.</summary>
        public List<(long TimeMs, byte[] Message)> Sent { get; } = [];

        /// <summary>The messages of type <typeparamref name="T"/> this client sent, with the client time.</summary>
        public IEnumerable<(long TimeMs, T Message)> Commands<T>()
            where T : ClientMessage =>
            Sent.Select(sent => (sent.TimeMs, Message: ClientMessage.Read(sent.Message))).Where(sent => sent.Message is T).Select(sent => (sent.TimeMs, (T)sent.Message));

        /// <summary>Table messages <paramref name="id"/> the server sent this client about <paramref name="table"/>: their fields, after the table's number.</summary>
        public IEnumerable<WireReader> Received(int table, ServerMessageId id) => Link.Sent
            .Where(message => message.Length >= 2 && message[0] == (byte)id && message[1] == table)
            .Select(message => new WireReader(message.AsMemory(2)));
    }

    /// <param name="name">The account (created with token <c>tok-name</c> unless it already exists).</param>
    /// <param name="room">The room to open.</param>
    /// <param name="options">The client's options.</param>
    /// <param name="token">The session token the client presents (default: the account's).</param>
    /// <param name="wait">Wait until the client is in the room (false for logins expected to fail).</param>
    /// <param name="attach">Called with the client before anything reaches it.</param>
    public Connection Connect(string name, string room = "beginner_lounge", ClientOptions? options = null, string? token = null, bool wait = true,
        Action<RoomClient>? attach = null)
    {
        if (!Database.Accounts.ContainsKey(name))
        {
            Database.Add(name, account => account.Token = $"tok-{name}");
        }

        Connection? connection = null;
        var roomClient = new RoomClient(room, GameCredentials.For(name, token ?? $"tok-{name}"), message =>
        {
            connection!.Sent.Add((NowMilliseconds, message));
            connection.ToServer.Enqueue((NowMilliseconds + LatencyMilliseconds, message));
        }, options ?? new ClientOptions { NextRandom = _ => 0 });
        attach?.Invoke(roomClient);
        var link = new FakeLink();
        var session = Lobby.OpenSession(room, _ => link) ?? throw new InvalidOperationException(room);
        connection = new Connection { Room = roomClient, Link = link, Session = session };
        _connections.Add(connection);
        Pump();

        if (wait)
        {
            RunUntil(() => roomClient.State == RoomState.InRoom, 2_000);
        }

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

                if (connection.Link.Closed && connection.ClosedDueMilliseconds < 0)
                {
                    connection.ClosedDueMilliseconds = NowMilliseconds + LatencyMilliseconds;
                }

                while (connection.ToClient.TryPeek(out var down) && down.DueMs <= NowMilliseconds)
                {
                    connection.ToClient.Dequeue();
                    connection.Room.Receive(down.Message);
                    moved = true;
                }

                // The channel's close reaches the client after what was sent before it (as GameClient reports it).
                if (!connection.CloseDelivered && connection.ClosedDueMilliseconds >= 0 && connection.ClosedDueMilliseconds <= NowMilliseconds
                    && connection.ToClient.Count == 0)
                {
                    connection.CloseDelivered = true;
                    connection.Room.OnChannelClosed();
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
