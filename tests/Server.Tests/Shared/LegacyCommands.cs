using System;
using System.IO;
using System.Text;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>
/// Reads a client's message about the room in the legacy protocol's layout (as the original applet sent it, in the recordings) and
/// gives the <see cref="ClientMessage"/> that means the same. Null for what the game protocol no longer carries (client statuses,
/// keep-alives), and for the tables' messages, which <c>RecordedGame</c> plays.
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

            return new ClientMessage.Login(input.ReadString(), input.ReadString(), input.ReadString(), input.ReadString(), 0, 0);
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
            'J' or 'L' or 'N' or 'P' or 'Q' or 'V' or '+' => null, // about tables
            'X' => new ClientMessage.Exit(),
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
