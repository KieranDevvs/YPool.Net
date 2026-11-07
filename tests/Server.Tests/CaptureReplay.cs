using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>
/// Drives a <see cref="Lobby"/> with the client half of a capture, on virtual time: the 15 ms physics tick and the
/// clock advance to each recorded client frame's timestamp before it is delivered.
/// </summary>
internal sealed class CaptureReplay
{
    public static readonly DateTimeOffset CaptureStart = new(2026, 10, 24, 23, 12, 43, TimeSpan.Zero);

    private readonly Dictionary<int, Dictionary<int, ClientSession>> _ports = [];
    private readonly HashSet<(int Connection, int Port)> _loggedIn = [];
    private long _nextTick = 15;

    public CaptureReplay(FakePersistence database)
    {
        Database = database;
        Clock = new FakeTimeProvider(CaptureStart);
        Scheduler = new ManualScheduler();
        Lobby = new Lobby(Scheduler, database, Clock, new ServerOptions(), NullLogger<Lobby>.Instance);
        Lobby.LoadRooms(database.RoomRows);

        // The sessions were recorded on the original physics (docs/divergences.md rows 54, 55): the server's results are what that did.
        Lobby.ConfigurePhysics = context =>
        {
            context.LegacyOutOfBoundsFix = true;
            context.LegacyCushionBounce = true;
        };
    }

    public FakePersistence Database { get; }

    public FakeTimeProvider Clock { get; }

    public ManualScheduler Scheduler { get; }

    public Lobby Lobby { get; }

    public long NowMilliseconds { get; private set; }

    /// <summary>Messages the server sent (in the game protocol), per capture connection, in order.</summary>
    public Dictionary<int, List<byte[]>> Sent { get; } = [];

    /// <summary>Port open replies (connection, port) and failures.</summary>
    public List<string> Transport { get; } = [];

    public void AdvanceTo(long timeMilliseconds)
    {
        while (_nextTick <= timeMilliseconds)
        {
            SetTime(_nextTick);
            Lobby.Tick();
            Scheduler.RunPending();
            _nextTick += 15;
        }

        SetTime(timeMilliseconds);
    }

    private void SetTime(long milliseconds)
    {
        if (milliseconds > NowMilliseconds)
        {
            Clock.SetUtcNow(CaptureStart.AddMilliseconds(milliseconds));
            NowMilliseconds = milliseconds;
        }
    }

    public void Deliver(int connection, LegacyFrame frame)
    {
        if (!_ports.TryGetValue(connection, out var ports))
        {
            _ports[connection] = ports = [];
        }

        if (!Sent.ContainsKey(connection))
        {
            Sent[connection] = [];
        }

        switch (frame.Kind)
        {
            case LegacyFrameKind.Open:
                var session = Lobby.OpenSession(frame.Name!, index =>
                {
                    Transport.Add($"{connection} open {frame.Name} -> {index}");
                    return new RecordingLink(Sent[connection], () => Transport.Add($"{connection} close {index}"));
                });

                if (session is null)
                {
                    Transport.Add($"{connection} fail {frame.Name}");
                }
                else
                {
                    ports[Lobby.FindRoom(frame.Name!)!.Index] = session;
                }

                break;
            case LegacyFrameKind.Data:
            case LegacyFrameKind.LargeData:
                // The recording's messages are in the legacy layout: delivered as the messages they mean.
                var login = _loggedIn.Add((connection, frame.Port));

                if (LegacyCommands.Translate(frame.Payload, login) is { } message)
                {
                    ports[frame.Port].Receive(message);
                }

                break;
            case LegacyFrameKind.Exit:
                foreach (var portSession in ports.Values)
                {
                    portSession.Close();
                }

                ports.Clear();
                break;
        }

        Scheduler.RunPending();
    }

    /// <summary>Replays every client frame of <paramref name="frames"/> in capture-time order, then lets the table settle.</summary>
    public void Run(IEnumerable<CapturedFrame> frames, long settleMilliseconds = 10_000)
    {
        long last = 0;

        foreach (var frame in frames.Where(captured => captured.Direction == FrameDirection.ClientToServer)
                     .OrderBy(captured => captured.TimeMilliseconds).ThenBy(captured => captured.Sequence))
        {
            AdvanceTo(frame.TimeMilliseconds);
            Deliver(frame.Connection, frame.Frame);
            last = frame.TimeMilliseconds;
        }

        AdvanceTo(last + settleMilliseconds);
    }

    private sealed class RecordingLink(List<byte[]> sink, Action onClose) : IClientLink
    {
        private bool _closed;

        public string RemoteAddress => "127.0.0.1";

        public void Send(ReadOnlySpan<byte> message)
        {
            if (!_closed)
            {
                sink.Add(message.ToArray());
            }
        }

        public void Close()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            onClose();
        }
    }
}
