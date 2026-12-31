using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Common.Protocol.Wire;
using ShotResult = YPool.Original.Pool.ShotResult;

namespace YPool.Server.Tests;

/// <summary>
/// Plays what was recorded at the original's tables by the proved rules: every command the players sent, at its time, and every shot
/// as it came out then. The two tables' confirming a start, which the original didn't have, is added.
/// </summary>
internal sealed class RecordedGame
{
    private readonly PlayerNumbers _players = new();
    private readonly Dictionary<int, string> _names = [];
    private IReadOnlyList<CapturedFrame> _frames = [];
    private RoomState _room = RoomRules.Open();

    /// <summary>What the rules refused, if anything.</summary>
    public List<string> Refused { get; } = [];

    /// <summary>How many of each command the rules took.</summary>
    public Dictionary<TableCommandKind, int> Taken { get; } = [];

    /// <summary>How the games ended, by the rules: who won, and whether it counts.</summary>
    public List<string> Results { get; } = [];

    /// <summary>The same as recorded: the changes of the ratings.</summary>
    public List<string> RecordedResults { get; } = [];

    public void Play(IReadOnlyList<CapturedFrame> frames)
    {
        var lastResult = default(CapturedFrame);
        _frames = frames;

        foreach (var frame in frames.OrderBy(captured => captured.TimeMilliseconds)
                     .ThenBy(captured => captured.Direction == FrameDirection.ClientToServer).ThenBy(captured => captured.Sequence))
        {
            var payload = frame.Frame.Payload;

            if (frame.Direction == FrameDirection.ClientToServer)
            {
                Take(frame, payload);
            }
            else if (payload.Length > 3 && payload.Span[0] == '=' && payload.Span[2] == 0x9B)
            {
                // Everyone at the table was sent it.
                if (lastResult is null || lastResult.Connection == frame.Connection || frame.TimeMilliseconds - lastResult.TimeMilliseconds > 1_000
                    || !lastResult.Frame.Payload.Span.SequenceEqual(payload.Span))
                {
                    lastResult = frame;
                    EndShot(payload.Span[1], new JavaDataReader(payload[3..]), frame.TimeMilliseconds);
                }
            }
            else if (payload.Length > 3 && payload.Span[0] == '=' && payload.Span[2] == '1' && frame.Connection == _names.Keys.Min())
            {
                // "alice has old rating 1200 and now have the new rating 1220 (+20)", and the same for the other one.
                var words = new JavaDataReader(payload[3..]).ReadString().Split(' ');

                if (words is [var name, "has", "old", .., var change] && change.StartsWith("(+", StringComparison.Ordinal))
                {
                    RecordedResults.Add(name);
                }
            }
        }
    }

    private void Take(CapturedFrame frame, ReadOnlyMemory<byte> payload)
    {
        if (frame.Frame.Kind == LegacyFrameKind.Exit)
        {
            if (_names.TryGetValue(frame.Connection, out var gone))
            {
                foreach (var number in _room.Tables.Keys.Order().ToArray())
                {
                    Do(number, TableCommandKind.LeaveRoom, gone, frame.TimeMilliseconds);
                }
            }

            return;
        }

        if (payload.IsEmpty || frame.Frame.Kind is not (LegacyFrameKind.Data or LegacyFrameKind.LargeData))
        {
            return;
        }

        var input = new JavaDataReader(payload);
        int command = input.ReadByte();

        if (!_names.TryGetValue(frame.Connection, out var name))
        {
            _names[frame.Connection] = input.ReadString()[3..];

            return;
        }

        var now = frame.TimeMilliseconds;

        switch (command)
        {
            case 'N':
                _room = RoomRules.OpenTable(_room, SettingsOf(input), _players.Of(name), now);
                break;
            case 'J':
                Do(input.ReadUnsignedByte(), TableCommandKind.Come, name, now);
                break;
            case 'L':
                Do(input.ReadUnsignedByte(), TableCommandKind.Leave, name, now);
                break;
            case '+':
                TakeAtTable(input.ReadUnsignedByte(), input, name, now);
                break;
        }
    }

    private void TakeAtTable(int table, JavaDataReader input, string name, long now)
    {
        var command = input.ReadUnsignedByte();

        switch (command)
        {
            case 'B':
                Do(table, TableCommandKind.Start, name, now);

                foreach (var seat in new[] { 0, 1 })
                {
                    if (_room.Tables[table].Game.Phase == RulesPhase.Confirming && TableRules.SeatAt(_room.Tables[table], seat).Sitter is > 0 and var sitter)
                    {
                        Do(table, TableCommandKind.Confirm, _players.NameOf(sitter), now);
                    }
                }

                break;
            case 'D':
                Do(table, TableCommandKind.Stand, name, now);
                break;
            case 'T':
                Do(table, TableCommandKind.Sit, name, now, input.ReadByte());
                break;
            case '{':
                Do(table, TableCommandKind.Resign, name, now);
                break;
            case '%':
                Do(table, TableCommandKind.SetPrivacy, name, now, input.ReadByte());
                break;
            case 0x82:
                input.ReadInt(); // the turn number
                Do(table, TableCommandKind.Strike, name, now, input.ReadInt());
                break;
            case 0x83:
                Do(table, TableCommandKind.Rerack, name, now);
                break;
            case 0x8E:
                Do(table, TableCommandKind.CallPocket, name, now, input.ReadInt());
                break;
            case 0x95:
                Do(table, TableCommandKind.ChooseGroup, name, now, input.ReadInt());
                break;
            case 0x9A:
                Do(table, TableCommandKind.PlaceBall, name, now, input.ReadInt());
                break;
            case 'C' or '0' or '1' or '(' or 0x80 or 0x81 or 0x85 or 0x91 or 0x9F:
                break; // chat, the focus, the cue, and what the servers ignored or now know for themselves
            default:
                throw new InvalidDataException($"{(char)command} ({command:x2}) isn't in the recordings");
        }
    }

    private void Do(int number, TableCommandKind kind, string name, long now, int choice = 0)
    {
        if (!_room.Tables.TryGetValue(number, out var table))
        {
            Refused.Add($"{now}: {name} {kind} {choice}: there is no table {number}");

            return;
        }

        var player = _players.Of(name);
        var seat = TableRules.SeatOf(table, player);
        var other = kind == TableCommandKind.Start && seat >= 0 ? TableRules.SeatAt(table, 1 - seat).Sitter : 0;
        var command = new TableCommand(kind, player, table.Opening, table.GameNumber, table.Turn, other, choice, false);

        // Whether a strike or a place is one the controls make is the physics' business: it was the original's.
        var first = kind == TableCommandKind.Start && FirstToStrike(number, now) is { } breaker ? Math.Max(TableRules.SeatOf(table, _players.Of(breaker)), 0) : 0;
        var facts = new TableFacts(true, table.Game.Phase == RulesPhase.Aiming && !table.Struck, true, first);
        var ended = _room.Results;
        var (room, why) = RoomRules.Do(_room, number, command, facts, now);
        _room = room;

        if (why == Refusal.None)
        {
            Taken[kind] = Taken.GetValueOrDefault(kind) + 1;
        }
        else
        {
            Refused.Add($"{now}: {name} {kind} {choice}: {why}");
        }

        AddResults(ended);
    }

    /// <summary>Who broke in the game that starts at <paramref name="now"/>: the draw came out so.</summary>
    private string? FirstToStrike(int table, long now)
    {
        foreach (var frame in _frames.Where(frame => frame.TimeMilliseconds >= now && frame.Direction == FrameDirection.ClientToServer).OrderBy(frame => frame.TimeMilliseconds))
        {
            var payload = frame.Frame.Payload.Span;

            if (payload.Length > 3 && payload[0] == '+' && payload[1] == table && payload[2] == 0x82)
            {
                return _names[frame.Connection];
            }
        }

        return null;
    }

    private void EndShot(int number, JavaDataReader input, long now)
    {
        var result = new ShotResult();
        result.Read(input);
        uint potted = 0;
        var eightPocket = -1;

        for (var i = 0; i < result.TurnPocketed.Count; i++)
        {
            potted |= 1u << result.TurnPocketed[i];
        }

        for (var i = 0; i + 3 < result.TurnInArea.Count; i += 4)
        {
            if (result.TurnInArea[i] == PoolRules.EightBall)
            {
                eightPocket = result.TurnInArea[i + 3];
            }
        }

        var ended = _room.Results;
        var shot = new Shot(result.FirstCollidedBall, result.SideCollided, potted, eightPocket, _room.Tables[number].Game.Break && result.FirstCollidedBall < 0);
        _room = RoomRules.ShotOver(_room, number, shot, now).Room;
        AddResults(ended);
    }

    private void AddResults(long before)
    {
        for (var number = before + 1; number <= _room.Results; number++)
        {
            var result = _room.News[number].Result;

            if (result.Rated)
            {
                Results.Add(_players.NameOf(result.Winner == 0 ? result.Player0 : result.Player1));
            }
        }
    }

    /// <summary>What the original's table properties say.</summary>
    private static TableSettings SettingsOf(JavaDataReader input)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);

        for (int count = input.ReadShort(); count > 0; count--)
        {
            var key = input.ReadString();
            properties[key] = input.ReadString();
        }

        var timer = properties.TryGetValue("timer", out var text) && int.TryParse(text, out var seconds) && seconds > 0 ? Math.Max(seconds, TableRules.ShortestTimer) : 0;

        return new TableSettings(
            properties.ContainsKey("nineBallGame") ? GameKind.NineBall : GameKind.EightBall,
            properties.ContainsKey("training"),
            properties.ContainsKey("rd"),
            timer,
            !properties.ContainsKey("ff"));
    }
}
