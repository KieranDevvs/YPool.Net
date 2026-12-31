using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using YPool.Common.Protocol.Wire;
using YPool.Original;
using YPool.Original.Numerics;
using YPool.Original.Pool;
using YPool.Server.Tests;
using BallGroup = YPool.Original.Pool.BallGroup;

namespace YPool.Client.Core.Tests.Original;

/// <summary>
/// A table of a recorded session, played by the original's physics from what the recorded server told a client at it: each shot is
/// played to its end, to be compared with the result the server then sent.
/// </summary>
internal sealed class OriginalTable
{
    private readonly IReadOnlyDictionary<string, string> _properties;
    private readonly PoolGame _game;
    private string? _own;

    public OriginalTable(IReadOnlyDictionary<string, string> properties)
    {
        _properties = properties;
        _game = new PoolGame(new PoolContext(() => 0.5));

        // The sessions are of 25 October 2026: with the mistakes that were fixed after that.
        RecordedPhysics.October2026Sessions(_game.Context);
        _game.Initialize(properties, new NullPoolHandler(), PoolGame.IsTraining(properties) || PoolGame.IsAutomatic(properties) ? 1 : 2);
        _game.Setup();
    }

    /// <summary>The server's results, and this table's own for the same shots.</summary>
    public List<(string Server, string Own)> Shots { get; } = [];

    /// <summary>The strikes and the table before each, as the shot recorder's first files had them (<see cref="OriginalShot"/>).</summary>
    public List<JsonObject> Strikes { get; } = [];

    /// <summary>The tables a recorded client was at, with every shot played.</summary>
    public static List<OriginalTable> Play(string session, int connection)
    {
        var properties = new Dictionary<int, Dictionary<string, string>>();
        var open = new Dictionary<int, OriginalTable>();
        var tables = new List<OriginalTable>();

        foreach (var frame in Capture.Load(session).Where(frame => frame.Connection == connection && frame.Direction == FrameDirection.ServerToClient
                     && frame.Frame.Kind == LegacyFrameKind.Data))
        {
            var input = new JavaDataReader(frame.Frame.Payload);
            int command = input.ReadByte();

            if (command == 'n')
            {
                properties[input.ReadUnsignedByte()] = ReadProperties(input);
            }
            else if (command == '=')
            {
                var number = input.ReadUnsignedByte();
                var about = input.ReadUnsignedByte();

                if (about == 'a')
                {
                    open[number] = new OriginalTable(properties[number]);
                    tables.Add(open[number]);
                }

                open.GetValueOrDefault(number)?.Receive(about, input);
            }
        }

        return tables;
    }

    private static Dictionary<string, string> ReadProperties(JavaDataReader input)
    {
        int count = input.ReadShort();
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);

        for (var i = 0; i < count; i++)
        {
            properties[input.ReadString()] = input.ReadString();
        }

        return properties;
    }

    /// <summary>A message about the table: what it says about the game is done.</summary>
    public void Receive(int command, JavaDataReader input)
    {
        switch (command)
        {
            case 'a':
                _game.Read(input);
                break;
            case 'b':
                _game.SetRunning(true);
                break;
            case 'd':
                _game.SetSeatStarted(input.ReadByte(), false);
                break;
            case 't':
                _game.SetSeatStarted(input.ReadByte(), true);
                break;
            case '[':
                _game.DoResign(input.ReadByte());
                break;
            case 'x':
                _game.DoStop();
                break;
            case 0x82:
                Strike(input);
                break;
            case 0x83:
                _game.ActionReset(input.ReadByte());
                break;
            case 0x86:
                _game.SelectGroup(_game.Turn, (BallGroup)input.ReadInt());
                break;
            case 0x8D:
                _game.DoSetSlot(_game.Turn, input.ReadInt());
                break;
            case 0x90:
                _game.DoNotifyTimeElapsed(ReadResult(input));
                break;
            case 0x9A:
                _game.DoUpdatePlacedBall(_game.Turn, input.ReadInt(), Fixed.FromRaw(input.ReadInt()), Fixed.FromRaw(input.ReadInt()));
                break;
            case 0x9B:
                var result = ReadResult(input);
                Shots.Add((Hex(result), _own ?? "no strike"));
                _own = null;
                _game.DoNotifyTStat(result, false);
                break;
        }
    }

    /// <summary>Plays the shot until the balls stop.</summary>
    private void Strike(JavaDataReader input)
    {
        int seat = input.ReadByte();
        var ball = input.ReadInt();
        int hint = input.ReadByte();
        var tip = ReadPoint(input);
        var spin = ReadPoint(input);
        Strikes.Add(Recorded(seat, ball, tip, spin, hint));

        if (!_game.DoStrike(seat, ball, tip, spin, ReadPoint(input), hint))
        {
            return;
        }

        _game.Engine.Active = true;

        for (var tick = 0; tick < ShotReplay.MaxTicks && _game.Engine.Moving; tick++)
        {
            _game.Engine.HandleTimer(15);
        }

        _own = Hex(_game.BuildShotResult());
    }

    private JsonObject Recorded(int seat, int ball, YIPoint tip, YIPoint spin, int hint) => new()
    {
        ["number"] = Strikes.Count + 1,
        ["timeUtc"] = "2026-10-25T00:00:00.0000000Z",
        ["table"] = 1,
        ["properties"] = new JsonObject(_properties.Select(property => KeyValuePair.Create(property.Key, (JsonNode?)property.Value))),
        ["shooter"] = null,
        ["mine"] = false,
        ["smoothMotion"] = false,
        ["strike"] = new JsonObject
        {
            ["turn"] = seat,
            ["ball"] = ball,
            ["cueTip"] = Recorded(tip),
            ["english"] = Recorded(spin),
            ["hintBall"] = hint,
        },
        ["interrupted"] = false,
        ["serverBeforeLocalStop"] = false,
        ["local"] = null,
        ["server"] = null,
        ["stateBefore"] = new JsonObject(PoolSnapshot.Describe(_game).Where(value => value.Value != 0).Select(value => KeyValuePair.Create(value.Key, (JsonNode?)value.Value))),
    };

    private static JsonObject Recorded(YIPoint point) => new() { ["rawX"] = point.X.Raw, ["rawY"] = point.Y.Raw };

    private static YIPoint ReadPoint(JavaDataReader input) => new(Fixed.FromRaw(input.ReadInt()), Fixed.FromRaw(input.ReadInt()));

    private static ShotResult ReadResult(JavaDataReader input)
    {
        var result = new ShotResult();
        result.Read(input);

        return result;
    }

    private static string Hex(ShotResult result)
    {
        var writer = new JavaDataWriter();
        result.Write(writer);

        return Convert.ToHexStringLower(writer.WrittenSpan);
    }
}
