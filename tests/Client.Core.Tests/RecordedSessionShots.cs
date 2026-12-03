using System;
using System.Collections.Generic;
using System.IO;
using Xunit;
using YPool.Client.Core.Room;

namespace YPool.Client.Core.Tests;

/// <summary>
/// Every shot of the recorded sessions, as the client saw them, written as a shot recorder file to the path in
/// YPOOL_SESSION_SHOTS (only when it's set), for the physics fuzzer's corpus of real games' shots
/// (tools/YPool.PhysicsFuzz corpus).
/// </summary>
public class RecordedSessionShots
{
    [Fact]
    public void EveryShotOfTheSessions()
    {
        if (Environment.GetEnvironmentVariable("YPOOL_SESSION_SHOTS") is not { } path)
        {
            return;
        }

        var captures = new List<ShotCapture>();

        foreach (var row in ClientReplayTests.Sessions)
        {
            var recorder = new ShotRecorder();
            ClientReplay.Run((string)row[0], (int)row[1], shotRecorder: recorder);
            captures.AddRange(recorder.Captures);
        }

        Assert.NotEmpty(captures);
        File.WriteAllBytes(path, ShotCaptureFile.Write(captures, includeFrames: false, new DateTime(2026, 11, 7, 0, 0, 0, DateTimeKind.Utc)));
    }
}
