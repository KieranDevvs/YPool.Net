using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>
/// Reads a client message in the legacy protocol's layout (as the original applet sent it, in the recordings) and
/// gives the <see cref="ClientMessage"/> that means the same. Null for what the game protocol no longer carries:
/// what the servers read and ignored (client statuses, the precision report, the shooter's own shot result, the
/// clock's "time ran out" notice, keep-alives).
/// </summary>
internal static class LegacyCommands
{
    /// <param name="payload">The message.</param>
    /// <param name="login">It is the first message on its channel (the login).</param>
    public static ClientMessage? Translate(ReadOnlyMemory<byte> payload, bool login)
    {
        var input = new JavaDataReader(payload);

        if (login)
        {
            input.ReadByte();

            return new ClientMessage.Login(input.ReadString(), input.ReadString(), input.ReadString(), input.ReadString());
        }

        int command = input.ReadByte();

        return command switch
        {
            '!' => null,
            'C' => new ClientMessage.Chat(input.ReadString()),
            'E' => new ClientMessage.ErrorReport(NulTerminated(input)),
            'F' => new ClientMessage.SetAvatar((byte)input.ReadByte()),
            'G' => new ClientMessage.Ping(input.ReadString()),
            'H' => new ClientMessage.Pong(input.ReadString()),
            'I' => new ClientMessage.Information(input.ReadString()),
            'J' => new ClientMessage.JoinTable(input.ReadUnsignedByte()),
            'L' => new ClientMessage.LeaveTable(input.ReadUnsignedByte()),
            'N' => new ClientMessage.NewTable(ReadHashtable(input)),
            'P' => new ClientMessage.Watch(input.ReadString()),
            'Q' => new ClientMessage.PlayNow(),
            'V' => new ClientMessage.DeclineInvitation(input.ReadString(), input.ReadString()),
            'X' => new ClientMessage.Exit(),
            '+' => TableCommand(input.ReadUnsignedByte(), input),
            '#' => new ClientMessage.PrivateChat(input.ReadString(), input.ReadString()),
            '~' => null,
            '_' => new ClientMessage.Ban(input.ReadString(), input.ReadInt(), input.ReadString()),
            '&' => new ClientMessage.DeclineAllInvitations(input.ReadBoolean()),
            '$' => new ClientMessage.Ignore(input.ReadString()),
            '%' => new ClientMessage.Unignore(input.ReadString()),
            '(' => new ClientMessage.Mute(input.ReadString(), input.ReadInt(), input.ReadString()),
            '^' => new ClientMessage.FriendsOnly(input.ReadBoolean()),
            20 => new ClientMessage.SetPreference(input.ReadString(), input.ReadString()),
            _ => throw new InvalidDataException($"unknown legacy command {command}"),
        };
    }

    private static ClientMessage? TableCommand(int table, JavaDataReader input)
    {
        int command = input.ReadByte();

        return command switch
        {
            '0' => new ClientMessage.Focus(table, false),
            '1' => new ClientMessage.Focus(table, true),
            'A' => new ClientMessage.Robot(table),
            'B' => new ClientMessage.StartGame(table),
            'C' => new ClientMessage.TableChat(table, input.ReadString()),
            'D' => new ClientMessage.Stand(table),
            'Q' => new ClientMessage.Boot(table, input.ReadString()),
            'T' => new ClientMessage.Sit(table, input.ReadByte()),
            'X' => new ClientMessage.CancelResponse(table, input.ReadBoolean(), input.ReadBoolean()),
            '^' => new ClientMessage.Invite(table, input.ReadString()),
            '{' => new ClientMessage.Resign(table, input.ReadByte()),
            '%' => new ClientMessage.Privacy(table, input.ReadByte()),
            '(' => null,
            '!' => new ClientMessage.CancelRequest(table, input.ReadBoolean()),
            unchecked((sbyte)0x80) => Cue(table, input),
            unchecked((sbyte)0x81) => English(table, input),
            unchecked((sbyte)0x82) => Strike(table, input),
            unchecked((sbyte)0x83) => new ClientMessage.Reset(table),
            unchecked((sbyte)0x85) => null, // the shooter's own shot result
            unchecked((sbyte)0x8E) => new ClientMessage.CallPocket(table, input.ReadInt()),
            unchecked((sbyte)0x91) => TimeExpired(table, input),
            unchecked((sbyte)0x95) => new ClientMessage.SelectGroup(table, input.ReadInt()),
            unchecked((sbyte)0x9A) => new ClientMessage.PlaceBall(table, input.ReadInt(), input.ReadInt(), input.ReadInt()),
            unchecked((sbyte)0x9F) => null, // the precision report
            _ => throw new InvalidDataException($"unknown legacy table command {command & 0xFF:x2}"),
        };
    }

    private static ClientMessage.Cue Cue(int table, JavaDataReader input)
    {
        input.ReadInt(); // the original's constant 20

        return new ClientMessage.Cue(table, input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt());
    }

    private static ClientMessage.English English(int table, JavaDataReader input)
    {
        input.ReadInt(); // the original's constant 8

        return new ClientMessage.English(table, input.ReadInt(), input.ReadInt());
    }

    private static ClientMessage.Strike Strike(int table, JavaDataReader input)
    {
        input.ReadInt(); // the turn number, which the servers ignored
        var ball = input.ReadInt();
        var hint = input.ReadByte();

        return new ClientMessage.Strike(table, ball, hint, input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt(), input.ReadInt());
    }

    private static ClientMessage.TimeExpired TimeExpired(int table, JavaDataReader input)
    {
        input.ReadInt(); // the turn number

        return new ClientMessage.TimeExpired(table);
    }

    private static KeyValuePair<string, string>[] ReadHashtable(JavaDataReader input)
    {
        int count = input.ReadShort();
        var properties = new List<KeyValuePair<string, string>>(Math.Max(count, 0));

        for (var i = 0; i < count; i++)
        {
            var key = input.ReadString();
            properties.Add(KeyValuePair.Create(key, input.ReadString()));
        }

        return [.. properties];
    }

    private static string NulTerminated(JavaDataReader input)
    {
        var text = new StringBuilder();

        while (input.Remaining > 0)
        {
            var character = input.ReadUnsignedByte();

            if (character == 0)
            {
                break;
            }

            text.Append((char)character);
        }

        return text.ToString();
    }
}
