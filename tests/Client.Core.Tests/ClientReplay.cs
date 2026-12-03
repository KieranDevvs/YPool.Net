using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// Plays one client session recorded from the original applet against the C# client: the recorded server messages are
/// fed in at their capture times, and the player's own actions (chat, sitting, aiming, strikes…) are replayed through
/// the client API at the times the original client sent them. Everything the client sends on its own — the login, the
/// numeric self-test, its shot results, pong replies, clock expiry — must come from the C# client itself.
/// </summary>
internal sealed class ClientReplay
{
    public sealed record Sent(long TimeMilliseconds, byte[] Message);

    public List<Sent> Actual { get; } = [];



    public List<byte[]> Expected { get; } = [];

    public List<string> Unmapped { get; } = [];

    /// <summary>The client's own result each time the balls stopped (the moment the server takes its result).</summary>
    public List<string> LocalResults { get; } = [];

    private bool _stopped = true;

    /// <summary>The server's shot results (<c>0x9B</c> bodies) this player received.</summary>
    public HashSet<string> ServerResults { get; } = [];

    public RoomClient Room { get; private set; } = null!;

    /// <summary>
    /// When set, a server shot result is held back until the client's own balls have stopped, so every shot's
    /// local physics can be compared with the server's (see <see cref="LocalResults"/>).
    /// </summary>
    public bool SettleBeforeResults { get; init; }

    /// <summary>Records the client's shots, when set.</summary>
    public ShotRecorder? ShotRecorder { get; init; }

    public static ClientReplay Run(string session, int connection, bool settleBeforeResults = false, ShotRecorder? shotRecorder = null)
    {
        var replay = new ClientReplay { SettleBeforeResults = settleBeforeResults, ShotRecorder = shotRecorder };
        replay.RunCore(Capture.Load(session).Where(frame => frame.Connection == connection).ToList());

        return replay;
    }

    private long _now;
    private long _nextTick = 15;

    private void RunCore(List<CapturedFrame> frames)
    {
        var yport = frames.First(frame => frame.Direction == FrameDirection.ClientToServer && frame.Frame.Kind == LegacyFrameKind.Open).Frame.Name!;
        var c2s = frames.Where(frame => frame.Direction == FrameDirection.ClientToServer && frame.Frame.Kind == LegacyFrameKind.Data).ToList();
        var s2c = frames.Where(frame => frame.Direction == FrameDirection.ServerToClient && frame.Frame.Kind == LegacyFrameKind.Data).ToList();

        var login = c2s[0].Frame.Payload.ToArray();
        var loginReader = new JavaDataReader(login);
        loginReader.ReadByte();
        var cookie = loginReader.ReadString();
        var token = loginReader.ReadString();
        var agent = loginReader.ReadString();
        var internationalCode = loginReader.ReadString();

        var options = new ClientOptions
        {
            InternationalCode = internationalCode,
            ReportedAgent = agent,
            ShotRecorder = ShotRecorder,
        };
        Room = new RoomClient(yport, new GameCredentials(cookie, token), message => Actual.Add(new Sent(_now, message)), options);
        Room.JoinedTable += table =>
        {
            // The sessions were recorded on the physics of the time: the server's results are what that did.
            RecordedPhysics.October2026Sessions(table.Pool.Context);
            table.BallsStopped += result =>
            {
                var writer = new JavaDataWriter();
                result.Write(writer);
                LocalResults.Add(Convert.ToHexStringLower(writer.WrittenSpan));
                _stopped = true;
            };
            table.ShotStarted += _ => _stopped = false;
        };

        // What the original client sent, as the messages it means (what the game protocol no longer carries, the
        // statuses, self-test, shot reports and clock notices the servers ignored, isn't expected).
        for (var i = 0; i < c2s.Count; i++)
        {
            if (LegacyCommands.Translate(c2s[i].Frame.Payload, login: i == 0) is { } expected)
            {
                Expected.Add(expected.ToArray());
            }
        }

        // The recorded server's messages, as the game protocol's.
        var translator = new LegacyServerMessages();

        // Server messages first when both happen in the same millisecond: client actions react to what arrived. Aim
        // updates are throttled by the client's timer (at most once a second, but the original's timer caught up in
        // bursts after stalls), so the replay sends each one when the original client did; the throttle itself has its
        // own test.
        var events = s2c.Select(frame => (TimeMs: frame.TimeMilliseconds, Order: 0, frame.Sequence, Frame: frame))
            .Concat(c2s.Skip(1).Select(frame => (TimeMs: frame.TimeMilliseconds, Order: 1, frame.Sequence, Frame: frame)))
            .OrderBy(entry => entry.TimeMs).ThenBy(entry => entry.Order).ThenBy(entry => entry.Sequence);

        foreach (var entry in events)
        {
            AdvanceTo(entry.TimeMs);

            if (entry.Order == 0)
            {
                var payload = entry.Frame.Frame.Payload.Span;

                if (payload.Length > 3 && payload[0] == '=' && payload[2] == 0x9b)
                {
                    ServerResults.Add(Convert.ToHexStringLower(payload[3..]));

                    if (SettleBeforeResults && Room.Tables[payload[1]]?.Client is { } settling)
                    {
                        // Hold the result until our balls have stopped too.
                        var limit = _now + 60_000;

                        while (!_stopped && !settling.IsClosed && _now < limit)
                        {
                            AdvanceTo(_now + 15);
                        }
                    }
                }

                foreach (var message in translator.Translate(entry.Frame.Frame.Payload))
                {
                    Room.Receive(message);
                }
            }
            else
            {
                Act(entry.Frame.Frame.Payload.ToArray());
            }
        }

        AdvanceTo(_now + 10_000);
    }


    private void AdvanceTo(long time)
    {
        while (_nextTick <= time)
        {
            _now = _nextTick;
            Room.Tick(_nextTick);
            _nextTick += 15;
        }

        _now = time;
        Room.SetTime(time);
    }


    /// <summary>Replays one recorded client message through the C# client's API.</summary>
    private void Act(byte[] payload)
    {
        var reader = new JavaDataReader(payload.AsMemory(1));

        switch ((char)payload[0])
        {
            case 'C':
                Room.SendChat(reader.ReadString());
                return;
            case 'N':
                Room.CreateTable(ReadTable(reader));
                return;
            case 'J':
                Room.JoinTable(reader.ReadUnsignedByte());
                return;
            case 'L':
                Room.LeaveTable(reader.ReadUnsignedByte());
                return;
            case 'X':
                Room.Exit();
                return;
            case 'Q':
                Room.PlayNow();
                return;
            case 'I':
                Room.RequestInformation(reader.ReadString());
                return;
            case '~':
                return; // RESOLUTION is sent by the client itself; ENDAD is not
            case 'H':
                return; // pong: automatic
            case '+':
                TableAct(reader.ReadUnsignedByte(), reader.ReadByte(), reader);
                return;
        }

        if (payload[0] == 0)
        {
            return;
        }

        Unmapped.Add(Convert.ToHexStringLower(payload));
    }

    private void TableAct(int number, int command, JavaDataReader reader)
    {
        var table = Room.Tables[number]?.Client;

        if (command == 'T' && table is null)
        {
            Room.Sit(number, reader.ReadByte());
            return;
        }

        if (table is null)
        {
            Unmapped.Add($"table {number} not joined for command {command}");
            return;
        }

        switch (command)
        {
            case 'T':
                table.Sit(reader.ReadByte());
                return;
            case '0':
            case '1':
                table.SetFocus(command == '1');
                return;
            case 'C':
                table.SendChat(reader.ReadString());
                return;
            case 'B':
                table.StartGame();
                return;
            case 'D':
                table.Stand();
                return;
            case '{':
                table.Resign();
                return;
            case '%':
                table.SetPrivacy(reader.ReadByte());
                return;
            case '!':
                table.RequestCancel(reader.ReadBoolean());
                return;
            case 'X':
                table.AnswerCancel(reader.ReadByte() != 0, reader.ReadByte() != 0);
                return;
            case '(':
                return; // clock expiry: automatic
        }

        switch (unchecked((byte)command))
        {
            case 0x80:
                reader.ReadInt(); // the legacy layout's constant 20
                table.SetCue(new CueState { TipX = reader.ReadInt(), TipY = reader.ReadInt(), OffsetX = reader.ReadInt(), OffsetY = reader.ReadInt(), Power = reader.ReadInt() });
                table.FlushAimNow();
                return;
            case 0x81:
                reader.ReadInt(); // the legacy layout's constant 8
                table.SetEnglish(new EnglishState { X = reader.ReadInt(), Y = reader.ReadInt() });
                table.FlushAimNow();
                return;
            case 0x82:
                var turnNumber = reader.ReadInt();
                var index = reader.ReadInt();
                int hintBall = reader.ReadByte();
                YIPoint cueTip = new();
                YIPoint englishOffset = new();
                YIPoint firstContact = new();
                cueTip.Read(reader);
                englishOffset.Read(reader);
                firstContact.Read(reader);

                if (turnNumber != table.Pool.TurnNumber)
                {
                    Unmapped.Add($"strike turn {turnNumber} but client is at {table.Pool.TurnNumber}");
                }

                table.SendStrike(index, cueTip, englishOffset, firstContact, hintBall);
                return;
            case 0x83:
                table.Reset();
                return;
            case 0x85:
            case 0x91:
            case 0x9f:
                return; // automatic
            case 0x8e:
                table.CallPocket(reader.ReadInt());
                return;
            case 0x95:
                var group = (BallGroup)reader.ReadInt();
                table.ChooseMyGroup(table.MySeat == 1 ? (group == BallGroup.Solids ? BallGroup.Stripes : BallGroup.Solids) : group);
                return;
            case 0x9a:
                table.PlaceBall(reader.ReadInt(), reader.ReadInt(), reader.ReadInt());
                return;
        }

        Unmapped.Add($"table command 0x{command & 0xff:x2}");
    }

    private static Dictionary<string, string> ReadTable(JavaDataReader reader)
    {
        int count = reader.ReadShort();
        var properties = new Dictionary<string, string>();

        for (var i = 0; i < count; i++)
        {
            properties[reader.ReadString()] = reader.ReadString();
        }

        return properties;
    }
}
