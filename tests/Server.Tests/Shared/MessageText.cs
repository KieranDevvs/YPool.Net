using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YPool.Common.Pool;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>
/// What the server's messages to one client mean, one line per legacy message, whichever protocol carried them: the
/// legacy layout (<see cref="Legacy"/>, as the recordings hold it) or the game protocol's (<see cref="Current"/>). A
/// <see cref="ServerMessageId.RoomSnapshot"/> or <see cref="ServerMessageId.PlayerArrived"/> comes out as the
/// lines of the legacy messages it replaces, and fields the protocol dropped (the server's protocol versions, the
/// game history it sent with a table's state, constant prefixes) are left out of both. One instance follows one
/// client's channel, since a game's state can only be read knowing its table's properties.
/// </summary>
internal sealed class MessageText
{
    private readonly Dictionary<int, Dictionary<string, string>> _tables = [];
    private int _legacyMessages;
    private string? _me;

    /// <summary>A message in the legacy layout.</summary>
    public List<string> Legacy(ReadOnlyMemory<byte> payload)
    {
        var input = new JavaDataReader(payload);
        var lines = new List<string>();
        _legacyMessages++;

        // The startup ("GAMES" and the versions), then the login's answer (byte 0, the name) or an alert.
        if (_legacyMessages == 1)
        {
            input.ReadString();
            lines.Add("ready");

            return lines;
        }

        if (_me is null && payload.Span[0] == 0)
        {
            input.ReadByte();
            _me = input.ReadString();
            lines.Add($"logged-in {Quote(_me)}");

            return lines;
        }

        var command = input.ReadUnsignedByte();

        switch (command)
        {
            case 'a': lines.Add($"alert {Quote(input.ReadString())}"); break;
            case 'c': lines.Add($"chat {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case 'd': lines.Add($"table-closed {input.ReadUnsignedByte()}"); break;
            case 'e': lines.Add($"enter {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case 'f': lines.Add($"flags {input.ReadLong()}"); break;
            case 'g': lines.Add($"pinged {Quote(input.ReadString())}"); break;
            case 'h': lines.Add($"ping-answered {Quote(input.ReadString())}"); break;
            case 'j': lines.Add($"joined {Quote(input.ReadString())} {input.ReadUnsignedByte()}"); break;
            case 'k': lines.Add($"ping-dispatched {Quote(input.ReadString())}"); break;
            case 'l': lines.Add($"left-table {Quote(input.ReadString())} {input.ReadUnsignedByte()}"); break;
            case 'm': lines.Add($"system {Quote(input.ReadString())}"); break;
            case 'n':
                var number = input.ReadUnsignedByte();
                int count = input.ReadShort();
                var properties = new List<KeyValuePair<string, string>>();

                for (var i = 0; i < count; i++)
                {
                    var key = input.ReadString();
                    properties.Add(KeyValuePair.Create(key, input.ReadString()));
                }

                lines.Add(TableOpened(number, properties));
                break;
            case 'o':
                int avatar = input.ReadByte();
                lines.Add($"avatar {Quote(input.ReadString())} {avatar}");
                break;
            case 'p': lines.Add($"privacy {input.ReadUnsignedByte()} {input.ReadByte()}"); break;
            case 'q': lines.Add($"booted {input.ReadUnsignedByte()} {Quote(input.ReadString())}"); break;
            case 's': lines.Add($"seat {input.ReadUnsignedByte()} {input.ReadByte()} {Quote(input.ReadString())}"); break;
            case 'x': lines.Add($"left {Quote(input.ReadString())}"); break;
            case 'v': lines.Add($"declined {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case 'w': lines.Add($"public-flags {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case 'y': lines.Add($"information {Quote(input.ReadString())} {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case '1': lines.Add($"friends {LegacyNames(input)}"); break;
            case '3': lines.Add($"private {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case '4': lines.Add($"ignored {LegacyNames(input)}"); break;
            case '6': lines.Add($"friends-only {input.ReadByte() != 0}"); break;
            case 20: lines.Add($"preference {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case 'i': lines.Add($"invited {input.ReadUnsignedByte()} {Quote(input.ReadString())}"); break;
            case 't': lines.Add($"rating {Quote(input.ReadString())} {input.ReadShort()}"); break;
            case '=': lines.Add(LegacyTable(input)); break;
            default: throw new InvalidDataException($"unknown legacy message {command}");
        }

        return lines;
    }

    private string LegacyTable(JavaDataReader input)
    {
        var table = input.ReadUnsignedByte();
        int command = input.ReadByte();
        var text = command switch
        {
            '1' => $"log {Quote(input.ReadString())}",
            '2' => $"focus {input.ReadByte()} {input.ReadBoolean()}",
            '5' => $"host {Quote(input.ReadString())}",
            '8' => $"seat-avatar {input.ReadByte()} {input.ReadByte()}",
            '9' => $"sit-begin {input.ReadByte()}",
            '=' => $"cancel-requested {input.ReadByte()} {input.ReadBoolean()}",
            '[' => $"resigned {input.ReadByte()}",
            'a' => $"state {GameState(table, input)} games {input.ReadInt()}", // the game history after it is left out
            'b' => "begin",
            'c' => $"chat {Quote(input.ReadString())} {Quote(input.ReadString())}",
            'd' => $"stood {input.ReadByte()}",
            't' => $"sat {input.ReadByte()} {input.ReadByte()} {Quote(input.ReadString())}",
            'x' => $"cancelled {input.ReadBoolean()} {Quote(input.ReadString())}",
            unchecked((sbyte)0x80) => $"cue {input.ReadByte()} {Skip(input)}{input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()}",
            unchecked((sbyte)0x81) => $"english {input.ReadByte()} {Skip(input)}{input.ReadInt()} {input.ReadInt()}",
            unchecked((sbyte)0x82) =>
                $"strike {input.ReadByte()} {input.ReadInt()} {input.ReadByte()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()}",
            unchecked((sbyte)0x83) => $"reset {input.ReadByte()}",
            unchecked((sbyte)0x86) => $"group {input.ReadInt()}",
            unchecked((sbyte)0x8D) => $"pocket {input.ReadInt()}",
            unchecked((sbyte)0x90) => $"time-expired {Result(input)}",
            unchecked((sbyte)0x9A) => $"placed {input.ReadInt()} {input.ReadInt()} {input.ReadInt()}",
            unchecked((sbyte)0x9B) => $"shot-result {Result(input)}",
            _ => throw new InvalidDataException($"unknown legacy table message {command & 0xFF:x2}"),
        };

        return $"table {table} {text}";
    }

    /// <summary>Messages in the game protocol, in order.</summary>
    public List<string> Lines(IEnumerable<byte[]> messages) => messages.SelectMany(message => Current(message)).ToList();

    /// <summary>A message in the game protocol.</summary>
    public List<string> Current(ReadOnlyMemory<byte> payload)
    {
        var input = new WireReader(payload);
        var id = (ServerMessageId)input.ReadUnsignedByte();
        var lines = new List<string>();

        switch (id)
        {
            case ServerMessageId.RoomReady: lines.Add("ready"); break;
            case ServerMessageId.LoggedIn:
                _me = input.ReadString();
                lines.Add($"logged-in {Quote(_me)}");
                break;
            case ServerMessageId.Alert: lines.Add($"alert {Quote(input.ReadString())}"); break;
            case ServerMessageId.Chat: lines.Add($"chat {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case ServerMessageId.TableClosed: lines.Add($"table-closed {input.ReadUnsignedByte()}"); break;
            case ServerMessageId.Flags: lines.Add($"flags {input.ReadLong()}"); break;
            case ServerMessageId.Pinged: lines.Add($"pinged {Quote(input.ReadString())}"); break;
            case ServerMessageId.PingAnswered: lines.Add($"ping-answered {Quote(input.ReadString())}"); break;
            case ServerMessageId.PlayerJoinedTable: lines.Add($"joined {Quote(input.ReadString())} {input.ReadUnsignedByte()}"); break;
            case ServerMessageId.PingDispatched: lines.Add($"ping-dispatched {Quote(input.ReadString())}"); break;
            case ServerMessageId.PlayerLeftTable: lines.Add($"left-table {Quote(input.ReadString())} {input.ReadUnsignedByte()}"); break;
            case ServerMessageId.SystemMessage: lines.Add($"system {Quote(input.ReadString())}"); break;
            case ServerMessageId.TableOpened:
                var number = input.ReadUnsignedByte();
                lines.Add(TableOpened(number, Properties(input)));
                break;
            case ServerMessageId.Avatar:
                int avatar = input.ReadByte();
                lines.Add($"avatar {Quote(input.ReadString())} {avatar}");
                break;
            case ServerMessageId.TablePrivacy: lines.Add($"privacy {input.ReadUnsignedByte()} {input.ReadByte()}"); break;
            case ServerMessageId.Booted: lines.Add($"booted {input.ReadUnsignedByte()} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Seat: lines.Add($"seat {input.ReadUnsignedByte()} {input.ReadByte()} {Quote(input.ReadString())}"); break;
            case ServerMessageId.PlayerLeft: lines.Add($"left {Quote(input.ReadString())}"); break;
            case ServerMessageId.InvitationDeclined: lines.Add($"declined {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case ServerMessageId.PublicFlags: lines.Add($"public-flags {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case ServerMessageId.Information: lines.Add($"information {Quote(input.ReadString())} {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case ServerMessageId.Friends: lines.Add($"friends {Names(input)}"); break;
            case ServerMessageId.PrivateChat: lines.Add($"private {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Ignored: lines.Add($"ignored {Names(input)}"); break;
            case ServerMessageId.FriendsOnly: lines.Add($"friends-only {input.ReadBoolean()}"); break;
            case ServerMessageId.Preference: lines.Add($"preference {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Invited: lines.Add($"invited {input.ReadUnsignedByte()} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Rating: lines.Add($"rating {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case ServerMessageId.PlayerArrived:
                var arrived = input.ReadString();
                Arrived(lines, arrived, input);
                lines.Add($"rating {Quote(arrived)} {input.ReadInt()}");
                break;
            case ServerMessageId.RoomSnapshot: Snapshot(lines, input); break;
            case >= ServerMessageId.TableLog: lines.Add(CurrentTable(id, input)); break;
            default: throw new InvalidDataException($"unknown message {id}");
        }

        input.EnsureFinished();

        return lines;
    }

    private void Snapshot(List<string> lines, WireReader input)
    {
        var others = new string[input.ReadCount(input.Remaining)];

        for (var i = 0; i < others.Length; i++)
        {
            others[i] = input.ReadString();
            Arrived(lines, others[i], input);
        }

        Arrived(lines, _me!, input);
        var tables = input.ReadCount(input.Remaining);

        for (var i = 0; i < tables; i++)
        {
            var number = input.ReadUnsignedByte();
            lines.Add(TableOpened(number, Properties(input)));
            var watchers = input.ReadCount(input.Remaining);

            for (var j = 0; j < watchers; j++)
            {
                lines.Add($"joined {Quote(input.ReadString())} {number}");
            }

            var seated = input.ReadCount(input.Remaining);

            for (var j = 0; j < seated; j++)
            {
                lines.Add($"seat {number} {input.ReadByte()} {Quote(input.ReadString())}");
            }
        }

        lines.Add($"system {Quote(input.ReadString())}");
        lines.Add($"rating {Quote(_me!)} {input.ReadInt()}");

        foreach (var other in others)
        {
            lines.Add($"rating {Quote(other)} {input.ReadInt()}");
        }

        lines.Add($"rating {Quote(_me!)} {input.ReadInt()}");
        lines.Add($"friends {Names(input)}");
        lines.Add($"ignored {Names(input)}");
        var preferences = input.ReadCount(input.Remaining);

        for (var i = 0; i < preferences; i++)
        {
            lines.Add($"preference {Quote(input.ReadString())} {Quote(input.ReadString())}");
        }

        lines.Add($"flags {input.ReadLong()}");
    }

    /// <summary>Someone in the room, as the original announced them: entered, public flags (if shown), avatar.</summary>
    private static void Arrived(List<string> lines, string name, WireReader input)
    {
        int avatar = input.ReadByte();
        lines.Add($"enter {Quote(name)} {Quote(name)}");

        if (input.ReadBoolean())
        {
            lines.Add($"public-flags {Quote(name)} {input.ReadInt()}");
        }

        lines.Add($"avatar {Quote(name)} {avatar}");
    }

    private string CurrentTable(ServerMessageId id, WireReader input)
    {
        var table = input.ReadUnsignedByte();
        var text = id switch
        {
            ServerMessageId.TableLog => $"log {Quote(input.ReadString())}",
            ServerMessageId.Focus => $"focus {input.ReadByte()} {input.ReadBoolean()}",
            ServerMessageId.Host => $"host {Quote(input.ReadString())}",
            ServerMessageId.SeatAvatar => $"seat-avatar {input.ReadByte()} {input.ReadByte()}",
            ServerMessageId.SitBegin => $"sit-begin {input.ReadByte()}",
            ServerMessageId.CancelRequested => $"cancel-requested {input.ReadByte()} {input.ReadBoolean()}",
            ServerMessageId.Resigned => $"resigned {input.ReadByte()}",
            ServerMessageId.GameState => $"state {GameState(table, input)} games {input.ReadInt()}",
            ServerMessageId.Begin => "begin",
            ServerMessageId.TableChat => $"chat {Quote(input.ReadString())} {Quote(input.ReadString())}",
            ServerMessageId.Stood => $"stood {input.ReadByte()}",
            ServerMessageId.Sat => $"sat {input.ReadByte()} {input.ReadByte()} {Quote(input.ReadString())}",
            ServerMessageId.Cancelled => $"cancelled {input.ReadBoolean()} {Quote(input.ReadString())}",
            ServerMessageId.Cue => $"cue {input.ReadByte()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()}",
            ServerMessageId.English => $"english {input.ReadByte()} {input.ReadInt()} {input.ReadInt()}",
            ServerMessageId.Strike =>
                $"strike {input.ReadByte()} {input.ReadInt()} {input.ReadByte()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()} {input.ReadInt()}",
            ServerMessageId.Reset => $"reset {input.ReadByte()}",
            ServerMessageId.GroupSelected => $"group {input.ReadInt()}",
            ServerMessageId.PocketCalled => $"pocket {input.ReadInt()}",
            ServerMessageId.TimeExpired => $"time-expired {Result(input)}",
            ServerMessageId.BallPlaced => $"placed {input.ReadInt()} {input.ReadInt()} {input.ReadInt()}",
            ServerMessageId.ShotResult => $"shot-result {Result(input)}",
            _ => throw new InvalidDataException($"unknown table message {id}"),
        };

        return $"table {table} {text}";
    }

    private string TableOpened(int number, IReadOnlyCollection<KeyValuePair<string, string>> properties)
    {
        _tables[number] = properties.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        return $"table-opened {number} {string.Join(",", properties.Select(pair => $"{Quote(pair.Key)}={Quote(pair.Value)}"))}";
    }

    /// <summary>A table's whole game, read for the table's game type and written out in the original's layout.</summary>
    private string GameState(int table, IWireReader input)
    {
        var properties = _tables.GetValueOrDefault(table) ?? [];
        var pool = new PoolGame(new PoolContext(() => 0.5));
        pool.Initialize(properties, new NullPoolHandler(), PoolGame.IsTraining(properties) || PoolGame.IsAutomatic(properties) ? 1 : 2);
        pool.Read(input);
        var java = new JavaDataWriter();
        pool.Write(java);

        return Convert.ToHexStringLower(java.WrittenSpan);
    }

    private static string Result(IWireReader input)
    {
        var result = new ShotResult();
        result.Read(input);
        var java = new JavaDataWriter();
        result.Write(java);

        return Convert.ToHexStringLower(java.WrittenSpan);
    }

    /// <summary>Reads past a constant the legacy layout carried (it adds nothing to the text).</summary>
    private static string Skip(JavaDataReader input)
    {
        input.ReadInt();

        return "";
    }

    private static List<KeyValuePair<string, string>> Properties(WireReader input)
    {
        var count = input.ReadCount(input.Remaining);
        var properties = new List<KeyValuePair<string, string>>();

        for (var i = 0; i < count; i++)
        {
            var key = input.ReadString();
            properties.Add(KeyValuePair.Create(key, input.ReadString()));
        }

        return properties;
    }

    private static string Names(WireReader input) =>
        $"[{string.Join(",", Enumerable.Range(0, input.ReadCount(input.Remaining)).Select(_ => Quote(input.ReadString())))}]";

    private static string LegacyNames(JavaDataReader input) =>
        $"[{string.Join(",", Enumerable.Range(0, Math.Max((int)input.ReadShort(), 0)).Select(_ => Quote(input.ReadString())))}]";

    private static string Quote(string text) => $"\"{text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{_tables.Count} tables known");
}
