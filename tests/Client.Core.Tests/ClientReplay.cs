using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Common.Protocol;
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

    public static ClientReplay Run(string session, int connection, bool settleBeforeResults = false)
    {
        var replay = new ClientReplay { SettleBeforeResults = settleBeforeResults };
        replay.RunCore(Capture.Load(session).Where(frame => frame.Connection == connection).ToList());

        return replay;
    }

    private long _now;
    private long _nextTick = 15;

    private void RunCore(List<CapturedFrame> frames)
    {
        var yport = frames.First(frame => frame.Direction == FrameDirection.ClientToServer && frame.Frame.Kind == FrameKind.Open).Frame.Name!;
        var c2s = frames.Where(frame => frame.Direction == FrameDirection.ClientToServer && frame.Frame.Kind == FrameKind.Data).ToList();
        var s2c = frames.Where(frame => frame.Direction == FrameDirection.ServerToClient && frame.Frame.Kind == FrameKind.Data).ToList();

        var login = c2s[0].Frame.Payload.ToArray();
        var loginReader = new JavaDataReader(login);
        loginReader.ReadByte();
        var cookie = loginReader.ReadString();
        var token = loginReader.ReadString();
        var agent = loginReader.ReadString();
        var internationalCode = loginReader.ReadString();

        var resolution = c2s.Select(frame => Utf(frame.Frame.Payload.ToArray(), 1, '~')).FirstOrDefault(text => text?.StartsWith("RESOLUTION ", StringComparison.Ordinal) == true);
        var precision = c2s.Select(frame => frame.Frame.Payload.ToArray()).Where(payload => payload.Length > 3 && payload[0] == '+' && payload[2] == 0x9f)
            .Select(payload => new JavaDataReader(payload.AsMemory(3)).ReadString()).FirstOrDefault();

        var options = new ClientOptions
        {
            InternationalCode = internationalCode,
            ReportedAgent = agent,
            ScreenSizeStatus = resolution?["RESOLUTION ".Length..],
            PrecisionReport = precision,
        };
        Room = new RoomClient(yport, new GameCredentials(cookie, token), message => Actual.Add(new Sent(_now, message)), options);
        Room.JoinedTable += table =>
        {
            table.BallsStopped += result =>
            {
                var writer = new JavaDataWriter();
                result.Write(writer);
                LocalResults.Add(Convert.ToHexStringLower(writer.WrittenSpan));
                _stopped = true;
            };
            table.ShotStarted += _ => _stopped = false;
        };

        foreach (var frame in c2s)
        {
            var payload = frame.Frame.Payload.ToArray();

            if (payload[0] == '~' && Utf(payload, 1, '~')!.StartsWith("ENDAD", StringComparison.Ordinal))
            {
                continue; // advertising status: the C# client has no ads
            }

            if (IsShotReport(payload))
            {
                continue; // timing-dependent: checked separately (see ShotReports)
            }

            Expected.Add(payload);
        }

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

                Room.Receive(entry.Frame.Frame.Payload);
            }
            else
            {
                Act(entry.Frame.Frame.Payload.ToArray());
            }
        }

        AdvanceTo(_now + 10_000);
    }

    private static bool IsAimUpdate(CapturedFrame frame)
    {
        var payload = frame.Frame.Payload.Span;
        return payload.Length >= 3 && payload[0] == '+' && (payload[2] == 0x80 || payload[2] == 0x81);
    }

    /// <summary>
    /// <c>0x85</c>, the client's own view of a finished shot. It is only sent if the local simulation settles before
    /// the server's result arrives, a race the replay can't reproduce exactly, so these are compared separately.
    /// </summary>
    public static bool IsShotReport(byte[] payload) => payload.Length >= 3 && payload[0] == '+' && payload[2] == 0x85;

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

    private static string? Utf(byte[] payload, int at, char command) =>
        payload.Length > at + 1 && payload[0] == command ? new JavaDataReader(payload.AsMemory(at)).ReadString() : null;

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
                var cue = new CueState();
                cue.Read(reader);
                table.SetCue(cue);
                table.FlushAimNow();
                return;
            case 0x81:
                var english = new EnglishState();
                english.Read(reader);
                table.SetEnglish(english);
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
