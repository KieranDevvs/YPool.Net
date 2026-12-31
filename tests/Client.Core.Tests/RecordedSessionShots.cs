using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Client.Core.Tests.Original;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// The shots of the recorded sessions, from the table as the original had it before each. Set YPOOL_SESSION_SHOTS to a path to
/// have them written there as a shot recorder file, for the physics fuzzer's corpus of real games' shots
/// (tools/YPool.PhysicsFuzz corpus).
/// </summary>
public class RecordedSessionShots
{
    private static readonly (string Session, int Connection)[] Sessions =
    [
        (Capture.ReferenceSession, 1),
        ("csharp_session_20261025_113444", 2),
        ("csharp_session_20261025_114339", 1),
    ];

    /// <summary>Whatever those players struck, today's controls can strike too, and it ends as a shot does.</summary>
    [Fact]
    public void EveryShotOfTheSessionsCanBePlayedToday()
    {
        var strikes = Sessions.SelectMany(session => OriginalTable.Play(session.Session, session.Connection)).SelectMany(table => table.Strikes).ToArray<JsonNode?>();
        var file = new JsonObject { ["format"] = ShotCaptureFile.Format, ["version"] = 1, ["shots"] = new JsonArray(strikes) };
        var captures = ShotCaptureFile.Read(Encoding.UTF8.GetBytes(file.ToJsonString()));

        Assert.Equal(45, captures.Count);
        Assert.All(captures, capture =>
        {
            var replay = capture.Replay(recordFrames: false);
            Assert.True(replay.Accepted);
            Assert.True(replay.Stopped);
            Assert.Empty(replay.Suspicious);
        });

        if (Environment.GetEnvironmentVariable("YPOOL_SESSION_SHOTS") is { } path)
        {
            File.WriteAllBytes(path, ShotCaptureFile.Write(captures, includeFrames: false, new DateTime(2026, 11, 7, 0, 0, 0, DateTimeKind.Utc)));
        }
    }
}
