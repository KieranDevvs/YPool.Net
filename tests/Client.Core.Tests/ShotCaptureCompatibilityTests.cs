using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// Shot recorder files written by earlier versions still load and replay the same. The file in
/// baselines/shots was exported before the settle-timing fix and before the code-style renames, so it names the
/// physics state by the old field names.
/// </summary>
public class ShotCaptureCompatibilityTests
{
    [Fact]
    public void AnOlderExportLoadsAndReplaysTheSame()
    {
        var path = Path.Combine(TestData.BaselinesDirectory, "shots", "ypool-shots-teleport-repro.json");
        var captures = ShotCaptureFile.Read(File.ReadAllBytes(path));
        Assert.Equal(2, captures.Count);
        Assert.Equal(Expected, Fingerprint(captures));
    }

    /// <summary>Each shot's starting positions and its replay's ending (16.16 values), one line per shot.</summary>
    private static string Fingerprint(System.Collections.Generic.IEnumerable<ShotCapture> captures)
    {
        var text = new StringBuilder();

        foreach (var capture in captures)
        {
            var before = capture.RestoreBefore();
            var replay = capture.Replay(false);
            var start = string.Join(" ", before.Balls.Select(ball => $"{ball.Index}:{ball.X},{ball.Y},{ball.PocketIndex}"));
            var end = string.Join(" ", replay.Outcome!.Balls.Select(ball => $"{ball.Index}:{ball.X},{ball.Y},{ball.Slot}"));
            text.Append(CultureInfo.InvariantCulture, $"shot {capture.Number}: start {start}; ticks {replay.Ticks}; end {end}; pocketed {string.Join(",", replay.Outcome.Pocketed)}\n");
        }

        return text.ToString();
    }

    // Replayed with the current physics: since balls already touching and still closing collide (docs/divergences.md
    // row 44), shot 1 ends differently from when it was recorded (balls 3 and 6 used to pass 4 px into each other).
    private const string Expected =
        "shot 1: start 0:10092544,9699328,-1 1:25755648,9764864,-1 2:27000832,10485760,-1 3:27000832,9043968,-1 4:28246016,8257536,-1 5:28246016,11272192,-1 6:28246016,9764864,-1 7:29491200,8978432,-1 8:29491200,10551296,-1 9:29491200,7536640,-1 10:29491200,11993088,-1 11:30736384,8257536,-1 12:30736384,11272192,-1 13:30736384,6750208,-1 14:30736384,12779520,-1 15:30736384,9764864,-1; ticks 153; end 0:25455092,9991687,-1 1:26360223,9039785,-1 2:27123372,10594430,-1 3:24538706,9049746,-1 4:28721074,7917575,-1 5:28324861,11390963,-1 6:28331311,9839010,-1 7:29491200,8978432,-1 8:29491200,10551296,-1 9:30024607,7064421,-1 10:29600197,12009359,-1 11:30792148,8304056,-1 12:30737019,11271746,-1 13:31553362,4440805,-1 14:27209847,15323985,-1 15:30736384,9764864,-1; pocketed \n" +
        "shot 2: start 0:25827003,10218206,-1 1:26479357,8887590,-1 2:27123372,10594430,-1 3:27794745,8815100,-1 4:28766631,7869355,-1 5:28324863,11390964,-1 6:28250635,9768878,-1 7:29491200,8978432,-1 8:29491200,10551296,-1 9:30024614,7064433,-1 10:29665075,12020923,-1 11:30792148,8304055,-1 12:30736384,11272192,-1 13:31553371,4440814,-1 14:27209858,15323995,-1 15:30736384,9764864,-1; ticks 221; end 0:15146351,6872699,-1 1:25829467,13454497,-1 2:27489103,11161126,-1 3:28052166,8907217,-1 4:28116759,6431525,-1 5:29036288,16241780,-1 6:28368921,10185841,-1 7:29649302,8987602,-1 8:29832701,10696237,-1 9:32034923,4702929,-1 10:31713871,12105153,-1 11:30792148,8304055,-1 12:32935465,12616249,-1 13:27268861,4161251,-1 14:26965743,15429728,-1 15:30746191,9755436,-1; pocketed \n";
}
