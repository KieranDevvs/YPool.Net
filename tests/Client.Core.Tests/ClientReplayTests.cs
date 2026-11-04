using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// The C# client, given what the server sent a client recorded from the original applet and that player's actions,
/// must send what the original client sent.
/// </summary>
public class ClientReplayTests(ITestOutputHelper output)
{
    public static TheoryData<string, int> Sessions => new()
    {
        { Capture.ReferenceSession, 1 },
        { Capture.ReferenceSession, 2 },
        { "csharp_session_20261025_113444", 1 },
        { "csharp_session_20261025_113444", 2 },
        { "csharp_session_20261025_114339", 1 },
        { "csharp_session_20261025_114339", 2 },
    };

    [Theory]
    [MemberData(nameof(Sessions))]
    public void ClientSendsWhatTheOriginalClientSent(string session, int connection)
    {
        var replay = ClientReplay.Run(session, connection);
        var sent = replay.Actual.Select(item => item.Message).Where(message => !ClientReplay.IsShotReport(message)).ToList();
        var (count, report) = Diff.Compare(replay.Expected, sent);
        output.WriteLine($"expected {replay.Expected.Count}, sent {replay.Actual.Count}, differences {count}");
        output.WriteLine(report);

        foreach (var unmappedMessage in replay.Unmapped)
        {
            output.WriteLine($"unmapped: {unmappedMessage}");
        }

        Assert.Empty(replay.Unmapped);
        Assert.True(count == 0, report);

        // Every shot result the client reported from its own simulation must equal the server's (0x85 body after
        // the turn number vs 0x9B body).
        var reports = replay.Actual.Select(item => item.Message).Where(ClientReplay.IsShotReport)
            .Select(message => Convert.ToHexStringLower(message.AsSpan(7))).ToList();
        output.WriteLine($"shot reports: {reports.Count}, matching the server: {reports.Count(replay.ServerResults.Contains)} of {replay.ServerResults.Count} results");
        Assert.All(reports, result => Assert.Contains(result, replay.ServerResults));
    }

    /// <summary>
    /// Every shot, simulated by the C# client from the strikes it sent or was relayed, must stop exactly where the
    /// server's simulation stopped (server results are held until the client's balls have stopped).
    /// </summary>
    [Theory]
    [MemberData(nameof(Sessions))]
    public void LocalPhysicsMatchesTheServerForEveryShot(string session, int connection)
    {
        var replay = ClientReplay.Run(session, connection, settleBeforeResults: true);
        output.WriteLine($"server results {replay.ServerResults.Count}, local results {replay.LocalResults.Count}");

        foreach (var localResult in replay.LocalResults.Where(result => !replay.ServerResults.Contains(result)))
        {
            output.WriteLine($"local result not sent by the server: {localResult}");
        }

        Assert.Equal(replay.ServerResults.Count, replay.LocalResults.Distinct().Count());
        Assert.All(replay.LocalResults, result => Assert.Contains(result, replay.ServerResults));
    }
}

/// <summary>LCS alignment of two message sequences, tolerating small reorders (see the server replay tests).</summary>
file static class Diff
{
    public const int ReorderWindow = 3;

    public static (int Count, string Text) Compare(List<byte[]> expected, List<byte[]> actual)
    {
        var expectedHex = expected.Select(Convert.ToHexStringLower).ToArray();
        var actualHex = actual.Select(Convert.ToHexStringLower).ToArray();
        var longestCommonSubsequence = new int[expectedHex.Length + 1, actualHex.Length + 1];

        for (var i = expectedHex.Length - 1; i >= 0; i--)
        {
            for (var j = actualHex.Length - 1; j >= 0; j--)
            {
                longestCommonSubsequence[i, j] = expectedHex[i] == actualHex[j] ? longestCommonSubsequence[i + 1, j + 1] + 1 : Math.Max(longestCommonSubsequence[i + 1, j], longestCommonSubsequence[i, j + 1]);
            }
        }

        var added = new List<int>();
        var removed = new List<int>();
        var x = 0;
        var y = 0;

        while (x < expectedHex.Length || y < actualHex.Length)
        {
            if (x < expectedHex.Length && y < actualHex.Length && expectedHex[x] == actualHex[y])
            {
                x++;
                y++;
            }
            else if (y < actualHex.Length && (x == expectedHex.Length || longestCommonSubsequence[x, y + 1] >= longestCommonSubsequence[x + 1, y]))
            {
                added.Add(y++);
            }
            else
            {
                removed.Add(x++);
            }
        }

        var builder = new StringBuilder();

        foreach (var removedIndex in removed.ToArray())
        {
            var match = added.FindIndex(addedIndex => actualHex[addedIndex] == expectedHex[removedIndex] && Math.Abs(addedIndex - removedIndex) <= ReorderWindow);

            if (match < 0)
            {
                continue;
            }

            builder.AppendLine($"  ~ [{removedIndex}->{added[match]}] reordered {Describe(expected[removedIndex])}");
            added.RemoveAt(match);
            removed.Remove(removedIndex);
        }

        foreach (var addedIndex in added)
        {
            builder.AppendLine($"  + [{addedIndex}] {Describe(actual[addedIndex])}");
        }

        foreach (var removedIndex in removed)
        {
            builder.AppendLine($"  - [{removedIndex}] {Describe(expected[removedIndex])}");
        }

        return (added.Count + removed.Count, builder.ToString());
    }

    public static string Describe(byte[] message)
    {
        var head = message.Length >= 3 && message[0] == '+' ? $"table {message[1]} cmd 0x{message[2]:x2}" : $"cmd 0x{message[0]:x2}";
        var hex = Convert.ToHexStringLower(message);

        return $"{head} {(hex.Length > 100 ? $"{hex[..100]}…" : hex)}";
    }
}
