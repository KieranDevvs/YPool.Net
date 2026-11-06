using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>A scripted client talking to a <see cref="Lobby"/> through a <see cref="FakeLink"/>.</summary>
internal sealed class TestClient
{
    private readonly ManualScheduler _scheduler;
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
        Send(writer =>
        {
            writer.WriteByte(0);
            writer.WriteString($"id={name}");
            writer.WriteString(token);
            writer.WriteString(agent);
            writer.WriteString("us");
        });

    public void Send(Action<JavaDataWriter> write)
    {
        var writer = new JavaDataWriter();
        write(writer);
        Session.Receive(writer.ToArray());
        _scheduler.RunPending();
    }

    /// <summary>A room command: command byte then its body.</summary>
    public void Command(char command, Action<JavaDataWriter>? body = null) => Send(writer =>
    {
        writer.WriteByte(command);
        body?.Invoke(writer);
    });

    /// <summary>A table command: <c>'+' table command body</c>.</summary>
    public void TableCommand(int table, int command, Action<JavaDataWriter>? body = null) => Send(writer =>
    {
        writer.WriteByte('+');
        writer.WriteByte(table);
        writer.WriteByte(command);
        body?.Invoke(writer);
    });

    /// <summary>Messages received since the last call.</summary>
    public List<byte[]> Drain()
    {
        var result = Link.Sent.Skip(_read).ToList();
        _read = Link.Sent.Count;

        return result;
    }

    /// <summary>Texts of the alerts (<c>'a'</c>) received since the last drain.</summary>
    public List<string> Alerts() => Drain().Where(message => message[0] == 'a').Select(message => new JavaDataReader(message.AsMemory(1)).ReadString()).ToList();

    public static bool IsRoomMessage(byte[] message, char command) => message.Length > 0 && message[0] == command;

    public static bool IsTableMessage(byte[] message, int table, int command) =>
        message.Length >= 3 && message[0] == '=' && message[1] == table && (sbyte)message[2] == (sbyte)command;
}
