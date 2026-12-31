using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>A scripted client talking to a <see cref="Lobby"/> through a <see cref="FakeLink"/>.</summary>
internal sealed class TestClient
{
    private readonly ManualScheduler _scheduler;
    private readonly MessageText _text = new();
    private readonly List<string> _lines = [];
    private int _followed;
    private int _read;
    private int _readLines;

    public TestClient(Lobby lobby, ManualScheduler scheduler, string room = "beginner_lounge", string ip = "127.0.0.1")
    {
        _scheduler = scheduler;
        Link = new FakeLink(ip);
        Session = lobby.OpenSession(room, _ => Link) ?? throw new InvalidOperationException($"no room {room}");
    }

    public FakeLink Link { get; }

    public ClientSession Session { get; }

    public void Login(string name, string token = "token", string agent = "test-agent", long carriesOn = 0, long screen = 0) =>
        Send(new ClientMessage.Login($"id={name}", token, agent, "us", carriesOn, screen));

    /// <summary>Sends a message as the client would (encoded, then decoded by the session).</summary>
    public void Send(ClientMessage message) => SendBytes(message.ToArray());

    /// <summary>Sends whatever bytes (to see what the server makes of a malformed message).</summary>
    public void SendBytes(byte[] message)
    {
        Session.Receive(message);
        _scheduler.RunPending();
    }

    /// <summary>
    /// Asks something of a table, as this client knows it: for the opening, the game and the turn it last heard of.
    /// </summary>
    public void Ask(int table, TableCommandKind kind, int choice = 0, string other = "", Aim aim = default, string reason = "", bool toLeave = false)
    {
        var seen = Table(table).State;
        Send(new ClientMessage.Ask(table, kind, seen.Opening, seen.GameNumber, seen.Turn, other, choice, toLeave) { Aim = aim, Reason = reason });
    }

    /// <summary>Takes a seat.</summary>
    public void Sit(int table, int seat) => Ask(table, TableCommandKind.Sit, seat);

    /// <summary>Presses start, against whoever sits opposite.</summary>
    public void Start(int table)
    {
        var seen = Table(table).State;
        var seat = TableRules.SeatOf(seen, Number);
        Ask(table, TableCommandKind.Start, other: Name(TableRules.SeatAt(seen, 1 - seat).Sitter));
    }

    /// <summary>The table as this client knows it by now.</summary>
    public SeenTable Table(int number)
    {
        Follow();

        return _text.Tables[number];
    }

    /// <summary>The numbers of the open tables this client knows.</summary>
    public IReadOnlyCollection<int> Tables
    {
        get
        {
            Follow();

            return _text.Tables.Keys;
        }
    }

    /// <summary>This player's number in <see cref="Table"/>.</summary>
    public int Number => _text.Players.Of(Session.Name!);

    /// <summary>The name behind a number in <see cref="Table"/>.</summary>
    public string Name(int player) => _text.Players.NameOf(player);

    /// <summary>Messages received since the last call.</summary>
    public List<byte[]> Drain() => DrainBoth().Messages;

    /// <summary>What was received since the last drain, in words (<see cref="MessageText"/>).</summary>
    public List<string> DrainLines() => DrainBoth().Lines;

    private (List<byte[]> Messages, List<string> Lines) DrainBoth()
    {
        Follow();
        var messages = Link.Sent.Skip(_read).ToList();
        var lines = _lines.Skip(_readLines).ToList();
        _read = Link.Sent.Count;
        _readLines = _lines.Count;

        return (messages, lines);
    }

    /// <summary>Takes in what has come since the last time.</summary>
    private void Follow()
    {
        for (; _followed < Link.Sent.Count; _followed++)
        {
            _lines.AddRange(_text.Current(Link.Sent[_followed]));
        }
    }

    /// <summary>Texts of the alerts received since the last drain.</summary>
    public List<string> Alerts() => Drain().Where(message => Is(message, ServerMessageId.Alert)).Select(message => Reader(message).ReadString()).ToList();

    /// <summary>Why the server ended this session, or didn't let it start, and what it said (since the last drain); null if it didn't.</summary>
    public (RoomExit Why, string Text)? ShownOut()
    {
        if (Drain().SingleOrDefault(message => Is(message, ServerMessageId.ShownOut)) is not { } last)
        {
            return null;
        }

        var reader = Reader(last);

        return ((RoomExit)reader.ReadUnsignedByte(), reader.ReadString());
    }

    public static bool Is(byte[] message, ServerMessageId id) => message.Length > 0 && message[0] == (byte)id;

    public static bool IsTable(byte[] message, int table, ServerMessageId id) => message.Length >= 2 && message[0] == (byte)id && message[1] == table;

    /// <summary>A reader at a room message's first field.</summary>
    public static WireReader Reader(byte[] message) => new(message.AsMemory(1));

    /// <summary>A reader at a table message's first field (after the table's number).</summary>
    public static WireReader TableReader(byte[] message) => new(message.AsMemory(2));
}
