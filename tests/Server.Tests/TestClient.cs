using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>A scripted client talking to a <see cref="Lobby"/> through a <see cref="FakeLink"/>.</summary>
internal sealed class TestClient
{
    private readonly ManualScheduler _scheduler;
    private readonly MessageText _text = new();
    private int _read;

    public TestClient(Lobby lobby, ManualScheduler scheduler, string room = "beginner_lounge", string ip = "127.0.0.1")
    {
        _scheduler = scheduler;
        Link = new FakeLink(ip);
        Session = lobby.OpenSession(room, _ => Link) ?? throw new InvalidOperationException($"no room {room}");
    }

    public FakeLink Link { get; }

    public ClientSession Session { get; }

    public void Login(string name, string token = "token", string agent = "test-agent") =>
        Send(new ClientMessage.Login($"id={name}", token, agent, "us"));

    /// <summary>Sends a message as the client would (encoded, then decoded by the session).</summary>
    public void Send(ClientMessage message) => SendBytes(message.ToArray());

    /// <summary>Sends whatever bytes (to see what the server makes of a malformed message).</summary>
    public void SendBytes(byte[] message)
    {
        Session.Receive(message);
        _scheduler.RunPending();
    }

    /// <summary>Messages received since the last call.</summary>
    public List<byte[]> Drain() => DrainBoth().Messages;

    /// <summary>
    /// The messages received since the last drain, as the lines of the legacy messages they stand for (see
    /// <see cref="MessageText"/>).
    /// </summary>
    public List<string> DrainLines() => DrainBoth().Lines;

    // Every message is described as it is drained (the description follows the channel's state).
    private (List<byte[]> Messages, List<string> Lines) DrainBoth()
    {
        var messages = Link.Sent.Skip(_read).ToList();
        _read = Link.Sent.Count;

        return (messages, messages.SelectMany(message => _text.Current(message)).ToList());
    }

    /// <summary>Texts of the alerts received since the last drain.</summary>
    public List<string> Alerts() => Drain().Where(message => Is(message, ServerMessageId.Alert)).Select(message => Reader(message).ReadString()).ToList();

    public static bool Is(byte[] message, ServerMessageId id) => message.Length > 0 && message[0] == (byte)id;

    public static bool IsTable(byte[] message, int table, ServerMessageId id) => message.Length >= 2 && message[0] == (byte)id && message[1] == table;

    /// <summary>A reader at a room message's first field.</summary>
    public static WireReader Reader(byte[] message) => new(message.AsMemory(1));

    /// <summary>A reader at a table message's first field (after the table's number).</summary>
    public static WireReader TableReader(byte[] message) => new(message.AsMemory(2));
}
