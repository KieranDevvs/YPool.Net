using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>Reads the proxy recordings in baselines/protocol (format in baselines/README.md).</summary>
internal static class Capture
{
    public const string ReferenceSession = "pool_session_20261025_001243";

    public static List<CapturedFrame> Load(string session = ReferenceSession)
    {
        var chunks = new Dictionary<(int, FrameDirection), List<(long T, byte[] Data)>>();

        foreach (var line in TestData.ReadLines(TestData.PathOf("protocol", $"{session}.ycap")))
        {
            var fields = line.Split(' ');

            if (fields.Length != 4 || (fields[1] != "C>S" && fields[1] != "S>C"))
            {
                continue;
            }

            var id = int.Parse(fields[0], CultureInfo.InvariantCulture);
            var dir = fields[1] == "C>S" ? FrameDirection.ClientToServer : FrameDirection.ServerToClient;
            var time = long.Parse(fields[2].AsSpan(2), CultureInfo.InvariantCulture);

            if (!chunks.TryGetValue((id, dir), out var list))
            {
                chunks[(id, dir)] = list = [];
            }

            list.Add((time, Convert.FromHexString(fields[3])));
        }

        var result = new List<CapturedFrame>();
        var seq = 0;

        foreach (var id in chunks.Keys.Select(key => key.Item1).Distinct().Order())
        {
            var down = Concat(chunks[(id, FrameDirection.ServerToClient)], out var downEnds, out var downTimes);
            var up = Concat(chunks[(id, FrameDirection.ClientToServer)], out var upEnds, out var upTimes);
            var upKey = BinaryPrimitives.ReadInt32BigEndian(down.AsSpan(6));
            var downKey = BinaryPrimitives.ReadInt32BigEndian(down.AsSpan(10));

            foreach (var (dir, data, start, key, ends, times) in new[]
            {
                (FrameDirection.ClientToServer, up, 1, upKey, upEnds, upTimes),
                (FrameDirection.ServerToClient, down, 14, downKey, downEnds, downTimes),
            })
            {
                var plain = data[start..];
                new LegacyKeystream(key).Apply(plain);
                var frames = new List<LegacyFrame>();
                LegacyFrameCodec.Parse(plain, dir, frames);
                long offset = start;

                foreach (var frame in frames)
                {
                    offset += EncodedLength(frame, dir, plain, (int)(offset - start));
                    var chunk = Array.FindIndex(ends, end => end >= offset);
                    result.Add(new CapturedFrame(id, dir, times[chunk], seq++, frame));
                }
            }
        }

        return result;
    }

    private static byte[] Concat(List<(long T, byte[] Data)> chunks, out long[] ends, out long[] times)
    {
        ends = new long[chunks.Count];
        times = new long[chunks.Count];
        var all = new List<byte>();

        for (var i = 0; i < chunks.Count; i++)
        {
            all.AddRange(chunks[i].Data);
            ends[i] = all.Count;
            times[i] = chunks[i].T;
        }

        return [.. all];
    }

    private static int EncodedLength(LegacyFrame frame, FrameDirection dir, byte[] plain, int at) => frame.Kind switch
    {
        LegacyFrameKind.Open => 1 + 2 + ModifiedUtf8Length(plain, at + 1) + (dir == FrameDirection.ServerToClient ? 4 : 0),
        LegacyFrameKind.Fail => 1 + 2 + ModifiedUtf8Length(plain, at + 1),
        LegacyFrameKind.Close => 1 + 4 + (dir == FrameDirection.ServerToClient && plain[at + 1] == 0 && plain[at + 2] == 4 ? 2 : 0),
        LegacyFrameKind.Data => 1 + 4 + 2 + frame.Payload.Length,
        LegacyFrameKind.LargeData => 1 + 4 + 4 + frame.Payload.Length,
        _ => 1,
    };

    private static int ModifiedUtf8Length(byte[] plain, int at) => BinaryPrimitives.ReadUInt16BigEndian(plain.AsSpan(at));

    public static string Describe(byte[] message)
    {
        if (message.Length == 0)
        {
            return "(empty)";
        }

        var reader = new JavaDataReader(message);
        int command = message[0];
        var head = command == '=' && message.Length >= 3 ? $"table {message[1]} cmd 0x{message[2]:x2}" : $"cmd 0x{command:x2} '{(command is >= 32 and < 127 ? (char)command : '?')}'";
        _ = reader;

        return $"{head} {Convert.ToHexStringLower(message)}";
    }
}
