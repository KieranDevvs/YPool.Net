using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>
/// What the server's messages to one client say, one line for each thing they tell: the original's, as the recordings hold them
/// (<see cref="Legacy"/>: those about the room; the tables' are for <c>RecordedGame</c>), or the game protocol's
/// (<see cref="Current"/>). One instance follows one client's channel, and keeps the tables as that client knows them.
/// </summary>
internal sealed class MessageText
{
    private int _legacyMessages;
    private string? _me;

    /// <summary>The players, by this client's numbers.</summary>
    public PlayerNumbers Players { get; } = new();

    /// <summary>The open tables as this client knows them.</summary>
    public Dictionary<int, SeenTable> Tables { get; } = [];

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
            case 'e': lines.Add($"enter {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case 'f': lines.Add($"flags {input.ReadLong()}"); break;
            case 'g': lines.Add($"pinged {Quote(input.ReadString())}"); break;
            case 'h': lines.Add($"ping-answered {Quote(input.ReadString())}"); break;
            case 'k': lines.Add($"ping-dispatched {Quote(input.ReadString())}"); break;
            case 'm': lines.Add($"system {Quote(input.ReadString())}"); break;
            case 'o':
                int avatar = input.ReadByte();
                lines.Add($"avatar {Quote(input.ReadString())} {avatar}");
                break;
            case 'x': lines.Add($"left {Quote(input.ReadString())}"); break;
            case 'w': lines.Add($"public-flags {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case 'y': lines.Add($"information {Quote(input.ReadString())} {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case '1': lines.Add($"friends {LegacyNames(input)}"); break;
            case '3': lines.Add($"private {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case '4': lines.Add($"ignored {LegacyNames(input)}"); break;
            case '6': lines.Add($"friends-only {input.ReadByte() != 0}"); break;
            case 20: lines.Add($"preference {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case 't': lines.Add($"rating {Quote(input.ReadString())} {input.ReadShort()}"); break;
            case 'd' or 'j' or 'l' or 'n' or 'p' or 'q' or 's' or 'v' or 'i' or '=': break; // about a table
            default: throw new InvalidDataException($"unknown legacy message {command}");
        }

        return lines;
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
                input.ReadLong(); // the login's number
                lines.Add($"logged-in {Quote(_me)}");
                break;
            case ServerMessageId.ShownOut: lines.Add($"shown-out {(RoomExit)input.ReadUnsignedByte()} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Alert: lines.Add($"alert {Quote(input.ReadString())}"); break;
            case ServerMessageId.Chat: lines.Add($"chat {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Flags: lines.Add($"flags {input.ReadLong()}"); break;
            case ServerMessageId.Pinged: lines.Add($"pinged {Quote(input.ReadString())}"); break;
            case ServerMessageId.PingAnswered: lines.Add($"ping-answered {Quote(input.ReadString())}"); break;
            case ServerMessageId.PingDispatched: lines.Add($"ping-dispatched {Quote(input.ReadString())}"); break;
            case ServerMessageId.SystemMessage: lines.Add($"system {Quote(input.ReadString())}"); break;
            case ServerMessageId.Avatar:
                int avatar = input.ReadByte();
                lines.Add($"avatar {Quote(input.ReadString())} {avatar}");
                break;
            case ServerMessageId.PlayerLeft: lines.Add($"left {Quote(input.ReadString())}"); break;
            case ServerMessageId.PublicFlags: lines.Add($"public-flags {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case ServerMessageId.Information: lines.Add($"information {Quote(input.ReadString())} {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case ServerMessageId.Friends: lines.Add($"friends {Names(input)}"); break;
            case ServerMessageId.PrivateChat: lines.Add($"private {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Ignored: lines.Add($"ignored {Names(input)}"); break;
            case ServerMessageId.FriendsOnly: lines.Add($"friends-only {input.ReadBoolean()}"); break;
            case ServerMessageId.Preference: lines.Add($"preference {Quote(input.ReadString())} {Quote(input.ReadString())}"); break;
            case ServerMessageId.Rating: lines.Add($"rating {Quote(input.ReadString())} {input.ReadInt()}"); break;
            case ServerMessageId.PlayerArrived:
                var arrived = input.ReadString();
                Arrived(lines, arrived, input);
                lines.Add($"rating {Quote(arrived)} {input.ReadInt()}");
                break;
            case ServerMessageId.RoomSnapshot: Snapshot(lines, input); break;
            case ServerMessageId.TableOpened: lines.Add(Opened(input)); break;
            case ServerMessageId.TableClosed:
                var closed = input.ReadUnsignedByte();
                Tables.Remove(closed);
                lines.Add($"table-closed {closed}");
                break;
            case ServerMessageId.GameResult:
                lines.Add($"result {input.ReadLong()} table {input.ReadUnsignedByte()} opening {input.ReadInt()} game {input.ReadInt()}"
                    + $" {Quote(input.ReadString())} {Quote(input.ReadString())} winner {input.ReadByte()} rated {input.ReadBoolean()}");
                break;
            case >= ServerMessageId.Table: lines.Add(AtTable(id, input)); break;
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
            lines.Add(Opened(input));
            var table = Tables.Values.Last();
            table.State = ReadTable(table, input);
            lines.Add($"table {table.Number} {Text(table.State)}");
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
        input.ReadLong(); // when the server started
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

    private string Opened(WireReader input)
    {
        var table = new SeenTable(input.ReadUnsignedByte(), input.ReadInt(), TableWire.ReadSettings(input), input.ReadString());
        Tables.Remove(table.Number);
        Tables.Add(table.Number, table);

        return $"table-opened {table.Number} {table.Settings.Kind}{(table.Settings.Training ? " training" : "")}{(table.Settings.Rated ? " rated" : "")}"
            + $" timer {table.Settings.Timer}{(table.Settings.Forfeits ? "" : " no-forfeits")} {Quote(table.Description)}";
    }

    private TableState ReadTable(SeenTable table, WireReader input) => TableWire.ReadTable(input, table.Settings, Players.Of(_me!), Players, SeenTable.Hour);

    private string AtTable(ServerMessageId id, WireReader input)
    {
        var table = Tables[input.ReadUnsignedByte()];
        var text = id switch
        {
            ServerMessageId.Table => Changed(table, input),
            ServerMessageId.Refused => $"refused {(TableCommandKind)input.ReadByte()} {(Refusal)input.ReadByte()} {Quote(input.ReadString())}",
            ServerMessageId.Notice => $"notice {(Notice)input.ReadByte()} {Quote(input.ReadString())} {Quote(input.ReadString())}",
            ServerMessageId.TableLog => $"log {Quote(input.ReadString())}",
            ServerMessageId.Focus => $"focus {input.ReadByte()} {input.ReadBoolean()}",
            ServerMessageId.TableChat => $"chat {Quote(input.ReadString())} {Quote(input.ReadString())}",
            ServerMessageId.Cue => $"{table.Cue = TableWire.ReadCue(input)}",
            _ => throw new InvalidDataException($"unknown table message {id}"),
        };

        return $"table {table.Number} {text}";
    }

    private string Changed(SeenTable table, WireReader input)
    {
        table.State = ReadTable(table, input);
        var text = Text(table.State);

        if (!table.State.There.Contains(Players.Of(_me!)))
        {
            return text;
        }

        table.News = (BallsNews)input.ReadByte();

        switch (table.News)
        {
            case BallsNews.Struck:
                table.Struck = input.ReadByte();
                table.Aim = new Aim(TableWire.ReadVec(input), TableWire.ReadVec(input), input.ReadByte(), default);

                return $"{text} struck {table.Struck}";
            case BallsNews.Stopped or BallsNews.Now:
                TableWire.ReadBalls(input, table.Settings.Kind, out var balls, out var rail);
                table.Balls = balls;
                table.Rail = rail;

                return $"{text} balls {table.News}";
            default:
                return text;
        }
    }

    /// <summary>A table: its host, who is there, who sits, and the game.</summary>
    private string Text(TableState table)
    {
        var there = string.Join(',', table.There.Select(player => Players.NameOf(player)));
        var game = !TableRules.IsRunning(table) ? "over" : table.GameNumber == 0 ? "running" : $"{table.GameNumber} turn {table.Turn} {table.Game.Phase} seat {table.Game.Turn}";

        return $"{table.Privacy} host {Players.NameOf(table.Host)} there [{there}] seats [{Text(table.Seat0)},{Text(table.Seat1)}] game {game}";
    }

    private string Text(Seat seat) =>
        $"{Players.NameOf(seat.Sitter)}{(seat.Owner != seat.Sitter ? $"/{Players.NameOf(seat.Owner)}" : "")}{(seat.Pressed >= 0 ? "!" : "")}{(seat.Confirmed ? "+" : "")}";

    private static string Names(WireReader input) =>
        $"[{string.Join(",", Enumerable.Range(0, input.ReadCount(input.Remaining)).Select(_ => Quote(input.ReadString())))}]";

    private static string LegacyNames(JavaDataReader input) =>
        $"[{string.Join(",", Enumerable.Range(0, Math.Max((int)input.ReadShort(), 0)).Select(_ => Quote(input.ReadString())))}]";

    private static string Quote(string text) => $"\"{text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Tables.Count} tables known");
}
