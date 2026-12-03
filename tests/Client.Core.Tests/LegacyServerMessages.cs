using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YPool.Common.Pool;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using YPool.Server.Rooms;

namespace YPool.Client.Core.Tests;

/// <summary>
/// Turns what a recorded server sent one client, in the legacy layout, into the game protocol's messages that mean the
/// same, as the C# server sends them: the burst of messages on entering the room becomes one
/// <see cref="ServerMessageId.RoomSnapshot"/>, each later arrival (entered, flags, avatar, rating) one
/// <see cref="ServerMessageId.PlayerArrived"/>, and the rest one for one. Stateful: one instance follows one channel.
/// </summary>
internal sealed class LegacyServerMessages
{
    private readonly Dictionary<int, Dictionary<string, string>> _tables = [];
    private int _count;
    private string? _me;
    private Snapshot? _snapshot;
    private Person? _arriving;

    private sealed class Person(string name)
    {
        public string Name { get; } = name;
        public int Avatar { get; set; }
        public int? Flags { get; set; }
    }

    private sealed record TableEntry(int Number, List<KeyValuePair<string, string>> Properties, List<string> Watchers, List<(int Seat, string Name)> Seats);

    private sealed class Snapshot
    {
        public List<Person> Others { get; } = [];
        public Person? Me { get; set; }
        public List<TableEntry> Tables { get; } = [];
        public string? Welcome { get; set; }
        public List<int> Ratings { get; } = [];
        public List<string> Friends { get; } = [];
        public List<string> Ignored { get; } = [];
        public List<(string Key, string Value)> Preferences { get; } = [];
    }

    /// <summary>The messages <paramref name="legacy"/> becomes (none while a burst is being gathered).</summary>
    public List<byte[]> Translate(ReadOnlyMemory<byte> legacy)
    {
        var input = new JavaDataReader(legacy);
        var output = new List<byte[]>();
        _count++;

        if (_count == 1)
        {
            input.ReadString();
            Emit(output, ServerMessage.Create(ServerMessageId.RoomReady));

            return output;
        }

        if (_me is null && legacy.Span[0] == 0)
        {
            input.ReadByte();
            _me = input.ReadString();
            Emit(output, ServerMessage.Create(ServerMessageId.LoggedIn).Text(_me));
            _snapshot = new Snapshot();

            return output;
        }

        var command = input.ReadUnsignedByte();

        if (_snapshot is not null && command != 'a')
        {
            Gather(command, input, output);

            return output;
        }

        if (_arriving is not null && command is 'w' or 'o' or 't')
        {
            Arrival(command, input, output);

            return output;
        }

        switch (command)
        {
            case 'a': Emit(output, ServerMessage.Create(ServerMessageId.Alert).Text(input.ReadString())); break;
            case 'c': Emit(output, ServerMessage.Create(ServerMessageId.Chat).Text(input.ReadString()).Text(input.ReadString())); break;
            case 'd': Emit(output, ServerMessage.Create(ServerMessageId.TableClosed, input.ReadUnsignedByte())); break;
            case 'e':
                _arriving = new Person(input.ReadString());
                input.ReadString();
                break;
            case 'f': Emit(output, ServerMessage.Create(ServerMessageId.Flags).Long(input.ReadLong())); break;
            case 'g': Emit(output, ServerMessage.Create(ServerMessageId.Pinged).Text(input.ReadString())); break;
            case 'h': Emit(output, ServerMessage.Create(ServerMessageId.PingAnswered).Text(input.ReadString())); break;
            case 'j': Emit(output, ServerMessage.Create(ServerMessageId.PlayerJoinedTable).Text(input.ReadString()).Byte(input.ReadUnsignedByte())); break;
            case 'k': Emit(output, ServerMessage.Create(ServerMessageId.PingDispatched).Text(input.ReadString())); break;
            case 'l': Emit(output, ServerMessage.Create(ServerMessageId.PlayerLeftTable).Text(input.ReadString()).Byte(input.ReadUnsignedByte())); break;
            case 'm': Emit(output, ServerMessage.Create(ServerMessageId.SystemMessage).Text(input.ReadString())); break;
            case 'n':
                var table = ReadTable(input);
                Emit(output, ServerMessage.Create(ServerMessageId.TableOpened, table.Number).Properties(Ordered(table.Properties)));
                break;
            case 'o':
                var avatar = input.ReadByte();
                Emit(output, ServerMessage.Create(ServerMessageId.Avatar).Byte(avatar).Text(input.ReadString()));
                break;
            case 'p': Emit(output, ServerMessage.Create(ServerMessageId.TablePrivacy, input.ReadUnsignedByte()).Byte(input.ReadByte())); break;
            case 'q': Emit(output, ServerMessage.Create(ServerMessageId.Booted, input.ReadUnsignedByte()).Text(input.ReadString())); break;
            case 's':
                var seatTable = input.ReadUnsignedByte();
                Emit(output, ServerMessage.Create(ServerMessageId.Seat, seatTable).Byte(input.ReadByte()).Text(input.ReadString()));
                break;
            case 'x': Emit(output, ServerMessage.Create(ServerMessageId.PlayerLeft).Text(input.ReadString())); break;
            case 'v': Emit(output, ServerMessage.Create(ServerMessageId.InvitationDeclined).Text(input.ReadString()).Text(input.ReadString())); break;
            case 'w': Emit(output, ServerMessage.Create(ServerMessageId.PublicFlags).Text(input.ReadString()).Int(input.ReadInt())); break;
            case 'y': Emit(output, ServerMessage.Create(ServerMessageId.Information).Text(input.ReadString()).Text(input.ReadString()).Int(input.ReadInt())); break;
            case '1': Emit(output, ServerMessage.Create(ServerMessageId.Friends).Names(ReadNames(input))); break;
            case '3': Emit(output, ServerMessage.Create(ServerMessageId.PrivateChat).Text(input.ReadString()).Text(input.ReadString())); break;
            case '4': Emit(output, ServerMessage.Create(ServerMessageId.Ignored).Names(ReadNames(input))); break;
            case '6': Emit(output, ServerMessage.Create(ServerMessageId.FriendsOnly).Bool(input.ReadByte() != 0)); break;
            case 20: Emit(output, ServerMessage.Create(ServerMessageId.Preference).Text(input.ReadString()).Text(input.ReadString())); break;
            case 'i': Emit(output, ServerMessage.Create(ServerMessageId.Invited, input.ReadUnsignedByte()).Text(input.ReadString())); break;
            case 't': Emit(output, ServerMessage.Create(ServerMessageId.Rating).Text(input.ReadString()).Int(input.ReadShort())); break;
            case '=': Emit(output, Table(input)); break;
            default: throw new InvalidDataException($"unknown legacy message {command}");
        }

        return output;
    }

    private void Arrival(int command, JavaDataReader input, List<byte[]> output)
    {
        var arriving = _arriving!;

        switch (command)
        {
            case 'w':
                input.ReadString();
                arriving.Flags = input.ReadInt();
                break;
            case 'o':
                arriving.Avatar = input.ReadByte();
                input.ReadString();
                break;
            default:
                input.ReadString();
                var message = ServerMessage.Create(ServerMessageId.PlayerArrived).Text(arriving.Name).Byte(arriving.Avatar).Bool(arriving.Flags is not null);

                if (arriving.Flags is { } flags)
                {
                    message.Int(flags);
                }

                Emit(output, message.Int(input.ReadShort()));
                _arriving = null;
                break;
        }
    }

    private void Gather(int command, JavaDataReader input, List<byte[]> output)
    {
        var snapshot = _snapshot!;

        switch (command)
        {
            case 'e':
                var name = input.ReadString();
                input.ReadString();

                if (name == _me && snapshot.Me is null)
                {
                    snapshot.Me = new Person(name);
                }
                else
                {
                    snapshot.Others.Add(new Person(name));
                }

                break;
            case 'w':
                input.ReadString();
                (snapshot.Me ?? snapshot.Others[^1]).Flags = input.ReadInt();
                break;
            case 'o':
                (snapshot.Me ?? snapshot.Others[^1]).Avatar = input.ReadByte();
                input.ReadString();
                break;
            case 'n':
                snapshot.Tables.Add(ReadTable(input));
                break;
            case 'j':
                var watcher = input.ReadString();
                snapshot.Tables[^1].Watchers.Add(watcher);
                break;
            case 's':
                input.ReadUnsignedByte();
                var seat = input.ReadByte();
                snapshot.Tables[^1].Seats.Add((seat, input.ReadString()));
                break;
            case 'm':
                snapshot.Welcome = input.ReadString();
                break;
            case 't':
                input.ReadString();
                snapshot.Ratings.Add(input.ReadShort());
                break;
            case '1':
                snapshot.Friends.AddRange(ReadNames(input));
                break;
            case '4':
                snapshot.Ignored.AddRange(ReadNames(input));
                break;
            case 20:
                var key = input.ReadString();
                snapshot.Preferences.Add((key, input.ReadString()));
                break;
            case 'f':
                Emit(output, Build(snapshot, input.ReadLong()));
                _snapshot = null;
                break;
            default:
                throw new InvalidDataException($"unexpected legacy message {command} on entering the room");
        }
    }

    private ServerMessage Build(Snapshot snapshot, long flags)
    {
        var message = ServerMessage.Create(ServerMessageId.RoomSnapshot).Count(snapshot.Others.Count);

        foreach (var other in snapshot.Others)
        {
            Describe(message.Text(other.Name), other);
        }

        Describe(message, snapshot.Me!);
        message.Count(snapshot.Tables.Count);

        foreach (var table in snapshot.Tables)
        {
            message.Byte(table.Number).Properties(Ordered(table.Properties)).Names(table.Watchers).Count(table.Seats.Count);

            foreach (var (seat, name) in table.Seats)
            {
                message.Byte(seat).Text(name);
            }
        }

        message.Text(snapshot.Welcome!);

        foreach (var rating in snapshot.Ratings)
        {
            message.Int(rating);
        }

        message.Names(snapshot.Friends).Names(snapshot.Ignored).Count(snapshot.Preferences.Count);

        foreach (var (key, value) in snapshot.Preferences)
        {
            message.Text(key).Text(value);
        }

        return message.Long(flags);
    }

    private static void Describe(ServerMessage message, Person person)
    {
        message.Byte(person.Avatar).Bool(person.Flags is not null);

        if (person.Flags is { } flags)
        {
            message.Int(flags);
        }
    }

    private ServerMessage Table(JavaDataReader input)
    {
        var table = input.ReadUnsignedByte();
        int command = input.ReadByte();

        return command switch
        {
            '1' => ServerMessage.Create(ServerMessageId.TableLog, table).Text(input.ReadString()),
            '2' => ServerMessage.Create(ServerMessageId.Focus, table).Byte(input.ReadByte()).Bool(input.ReadBoolean()),
            '5' => ServerMessage.Create(ServerMessageId.Host, table).Text(input.ReadString()),
            '8' => ServerMessage.Create(ServerMessageId.SeatAvatar, table).Byte(input.ReadByte()).Byte(input.ReadByte()),
            '9' => ServerMessage.Create(ServerMessageId.SitBegin, table).Byte(input.ReadByte()),
            '=' => ServerMessage.Create(ServerMessageId.CancelRequested, table).Byte(input.ReadByte()).Bool(input.ReadBoolean()),
            '[' => ServerMessage.Create(ServerMessageId.Resigned, table).Byte(input.ReadByte()),
            'a' => GameState(table, input),
            'b' => ServerMessage.Create(ServerMessageId.Begin, table),
            'c' => ServerMessage.Create(ServerMessageId.TableChat, table).Text(input.ReadString()).Text(input.ReadString()),
            'd' => ServerMessage.Create(ServerMessageId.Stood, table).Byte(input.ReadByte()),
            't' => ServerMessage.Create(ServerMessageId.Sat, table).Byte(input.ReadByte()).Byte(input.ReadByte()).Text(input.ReadString()),
            'x' => ServerMessage.Create(ServerMessageId.Cancelled, table).Bool(input.ReadBoolean()).Text(input.ReadString()),
            unchecked((sbyte)0x80) => Ints(ServerMessage.Create(ServerMessageId.Cue, table).Byte(input.ReadByte()), input, skip: 1, count: 5),
            unchecked((sbyte)0x81) => Ints(ServerMessage.Create(ServerMessageId.English, table).Byte(input.ReadByte()), input, skip: 1, count: 2),
            unchecked((sbyte)0x82) => Ints(ServerMessage.Create(ServerMessageId.Strike, table).Byte(input.ReadByte()).Int(input.ReadInt()).Byte(input.ReadByte()), input, 0, 6),
            unchecked((sbyte)0x83) => ServerMessage.Create(ServerMessageId.Reset, table).Byte(input.ReadByte()),
            unchecked((sbyte)0x86) => ServerMessage.Create(ServerMessageId.GroupSelected, table).Int(input.ReadInt()),
            unchecked((sbyte)0x8D) => ServerMessage.Create(ServerMessageId.PocketCalled, table).Int(input.ReadInt()),
            unchecked((sbyte)0x90) => Result(ServerMessage.Create(ServerMessageId.TimeExpired, table), input),
            unchecked((sbyte)0x9A) => Ints(ServerMessage.Create(ServerMessageId.BallPlaced, table), input, 0, 3),
            unchecked((sbyte)0x9B) => Result(ServerMessage.Create(ServerMessageId.ShotResult, table), input),
            _ => throw new InvalidDataException($"unknown legacy table message {command & 0xFF:x2}"),
        };
    }

    private ServerMessage GameState(int table, JavaDataReader input)
    {
        var properties = _tables.GetValueOrDefault(table) ?? [];
        var pool = new PoolGame(new PoolContext(() => 0.5));
        pool.Initialize(properties, new NullPoolHandler(), PoolGame.IsTraining(properties) || PoolGame.IsAutomatic(properties) ? 1 : 2);
        pool.Read(input);

        // The game history that followed is left out: the client never read it.
        return ServerMessage.Create(ServerMessageId.GameState, table).Data(pool).Int(input.ReadInt());
    }

    private static ServerMessage Result(ServerMessage message, JavaDataReader input)
    {
        var result = new ShotResult();
        result.Read(input);

        return message.Data(result);
    }

    private static ServerMessage Ints(ServerMessage message, JavaDataReader input, int skip, int count)
    {
        for (var i = 0; i < skip; i++)
        {
            input.ReadInt(); // the legacy layout's constant prefix
        }

        for (var i = 0; i < count; i++)
        {
            message.Int(input.ReadInt());
        }

        return message;
    }

    private TableEntry ReadTable(JavaDataReader input)
    {
        var number = input.ReadUnsignedByte();
        int count = input.ReadShort();
        var properties = new List<KeyValuePair<string, string>>();

        for (var i = 0; i < count; i++)
        {
            var key = input.ReadString();
            properties.Add(KeyValuePair.Create(key, input.ReadString()));
        }

        _tables[number] = properties.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        return new TableEntry(number, properties, [], []);
    }

    /// <summary>Properties in the order given (as the original server wrote them).</summary>
    private static Dictionary<string, string> Ordered(List<KeyValuePair<string, string>> properties)
    {
        var ordered = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, value) in properties)
        {
            ordered[key] = value;
        }

        return ordered;
    }

    private static List<string> ReadNames(JavaDataReader input)
    {
        int count = input.ReadShort();
        var names = new List<string>();

        for (var i = 0; i < count; i++)
        {
            names.Add(input.ReadString());
        }

        return names;
    }

    private static void Emit(List<byte[]> output, ServerMessage message)
    {
        using (message)
        {
            output.Add(message.Span.ToArray());
        }
    }
}
