using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using YPool.Common.Protocol;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Tests;

/// <summary>
/// Replays the client side of the reference session recorded from the original (two players, an 8-ball game) into
/// the C# server and compares what it sends each client with what the original server sent, message by message.
/// </summary>
public class CaptureReplayTests(ITestOutputHelper output)
{
    internal static FakePersistence AccountsFor(List<CapturedFrame> frames)
    {
        var database = new FakePersistence();

        foreach (var frame in frames.Where(captured => captured.Direction == FrameDirection.ClientToServer && captured.Frame.Kind == FrameKind.Data))
        {
            var reader = new JavaDataReader(frame.Frame.Payload);

            if (frame.Frame.Payload.Length < 3 || frame.Frame.Payload.Span[0] != 0 || frame.Frame.Payload.Span[1] != 0)
            {
                continue;
            }

            reader.ReadByte();
            var cookie = reader.ReadString();

            if (!cookie.StartsWith("id=", StringComparison.Ordinal))
            {
                continue;
            }

            var token = reader.ReadString();
            var name = cookie[3..];

            if (database.Accounts.TryGetValue(name, out var existing))
            {
                existing.OtherTokens.Add(token);
            }
            else
            {
                database.Add(name, account => account.Token = token);
            }
        }

        return database;
    }

    /// <summary>
    /// The reference session recorded from the original must replay identically. The <c>csharp_session_*</c> recordings
    /// were made with the original applet against the C# server (tools/applet-test): they guard against regressions.
    /// </summary>
    [Theory]
    [InlineData(Capture.ReferenceSession)]
    [InlineData("csharp_session_20261025_113444")] // training table
    [InlineData("csharp_session_20261025_114339")] // two players, two rated 8-ball games
    public void ServerSendsWhatTheRecordedServerSent(string session)
    {
        var frames = Capture.Load(session);
        var database = AccountsFor(frames);
        Assert.NotEmpty(database.Accounts);
        var replay = new CaptureReplay(database);
        replay.Run(frames);

        var report = new StringBuilder();
        var mismatches = 0;

        foreach (var connection in frames.Select(frame => frame.Connection).Distinct().Order())
        {
            var expected = frames
                .Where(frame => frame.Connection == connection && frame.Direction == FrameDirection.ServerToClient && frame.Frame.Kind == FrameKind.Data)
                .Select(frame => frame.Frame.Payload.ToArray()).ToList();
            var actual = replay.Sent[connection];
            report.AppendLine($"connection {connection}: expected {expected.Count} messages, got {actual.Count}");
            var (differences, text) = Compare(expected, actual);
            mismatches += differences;
            report.Append(text);
        }

        output.WriteLine(report.ToString());
        output.WriteLine(string.Join("\n", replay.Transport));
        Assert.True(mismatches == 0, report.ToString());
    }

    /// <summary>
    /// Aligns the two sequences (LCS) and lists the differences. A message that only moved by up to
    /// <see cref="ReorderWindow"/> places is reported as reordered but not counted: capture timestamps have 1 ms
    /// resolution, so when both players' frames arrived in the same millisecond their true order is unknown.
    /// </summary>
    internal const int ReorderWindow = 3;

    internal static (int Count, string Text) Compare(List<byte[]> expected, List<byte[]> actual)
    {
        var expectedKeys = expected.Select(Key).ToArray();
        var actualKeys = actual.Select(Key).ToArray();
        var longestCommonSubsequence = new int[expectedKeys.Length + 1, actualKeys.Length + 1];

        for (var i = expectedKeys.Length - 1; i >= 0; i--)
        {
            for (var j = actualKeys.Length - 1; j >= 0; j--)
            {
                longestCommonSubsequence[i, j] = expectedKeys[i] == actualKeys[j] ? longestCommonSubsequence[i + 1, j + 1] + 1 : Math.Max(longestCommonSubsequence[i + 1, j], longestCommonSubsequence[i, j + 1]);
            }
        }

        var added = new List<int>();
        var removed = new List<int>();
        var x = 0;
        var y = 0;

        while (x < expectedKeys.Length || y < actualKeys.Length)
        {
            if (x < expectedKeys.Length && y < actualKeys.Length && expectedKeys[x] == actualKeys[y])
            {
                x++;
                y++;
            }
            else if (y < actualKeys.Length && (x == expectedKeys.Length || longestCommonSubsequence[x, y + 1] >= longestCommonSubsequence[x + 1, y]))
            {
                added.Add(y++);
            }
            else
            {
                removed.Add(x++);
            }
        }

        var report = new StringBuilder();

        foreach (var removedIndex in removed.ToArray())
        {
            var match = added.FindIndex(addedIndex => actualKeys[addedIndex] == expectedKeys[removedIndex] && Math.Abs(addedIndex - removedIndex) <= ReorderWindow);

            if (match < 0)
            {
                continue;
            }

            report.AppendLine($"  ~ [{removedIndex}->{added[match]}] reordered {Capture.Describe(expected[removedIndex])}");
            added.RemoveAt(match);
            removed.Remove(removedIndex);
        }

        foreach (var addedIndex in added)
        {
            report.AppendLine($"  + [{addedIndex}] {Capture.Describe(actual[addedIndex])}");
        }

        foreach (var removedIndex in removed)
        {
            report.AppendLine($"  - [{removedIndex}] {Capture.Describe(expected[removedIndex])}");
        }

        return (added.Count + removed.Count, report.ToString());
    }

    internal static string Key(byte[] message) => Convert.ToHexStringLower(MessageMask.Apply(message));
}

/// <summary>Blanks the parts of a message that legitimately differ between runs (wall-clock times).</summary>
file static class MessageMask
{
    public static byte[] Apply(byte[] message) => message;
}
