using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// Shot recorder files written by earlier versions still load. The file in baselines/shots was exported before the
/// settle-timing fix and before the code-style renames, so it names the table's state by the old field names, and its strikes
/// are of the first kind (<see cref="Common.Pool.FormerStrike"/>).
/// </summary>
public class ShotCaptureCompatibilityTests
{
    /// <summary>Whatever is wrong with a file is told as that, and never ends the program.</summary>
    [Theory]
    [InlineData("""{"format": 5}""")]
    [InlineData("""{"format": "ypool-shots"}""")]
    [InlineData("""{"format": "ypool-shots", "version": "3"}""")]
    [InlineData("""{"format": "ypool-shots", "version": 3}""")]
    [InlineData("""{"format": "ypool-shots", "version": 3, "shots": 7}""")]
    [InlineData("""{"format": "ypool-shots", "version": 3, "shots": [7]}""")]
    [InlineData("""{"format": "ypool-shots", "version": 3, "shots": [{}]}""")]
    [InlineData("""{"format": "ypool-shots", "version": 3, "shots": [{"number": 1}]}""")]
    [InlineData("""{"format": "ypool-shots", "version": 1, "shots": [{"number": 1, "properties": 4}]}""")]
    public void ADamagedFileIsOnlyAFileThatCannotBeRead(string file) =>
        Assert.Throws<InvalidDataException>(() => ShotCaptureFile.Read(Encoding.UTF8.GetBytes(file)));

    [Fact]
    public void AnOlderExportLoadsAndReplays()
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

    // The balls start where the file says. They end where the physics of today takes them: a file's strike is read as it was aimed, so
    // shot 1, a break that named no ball, is now one with the extra power.
    private const string Expected =
        "shot 1: start 0:10092544,9699328,-1 1:25755648,9764864,-1 2:27000832,10485760,-1 3:27000832,9043968,-1 4:28246016,8257536,-1 5:28246016,11272192,-1 6:28246016,9764864,-1 7:29491200,8978432,-1 8:29491200,10551296,-1 9:29491200,7536640,-1 10:29491200,11993088,-1 11:30736384,8257536,-1 12:30736384,11272192,-1 13:30736384,6750208,-1 14:30736384,12779520,-1 15:30736384,9764864,-1; ticks 224; end 0:25688830,10037975,-1 1:25399945,6032146,-1 2:26327130,11862164,-1 3:26508338,7888233,-1 4:28083531,7217849,-1 5:26745483,13364447,-1 6:27741803,9728458,-1 7:29553967,8874395,-1 8:29289543,10634173,-1 9:29765035,6826894,-1 10:28839019,12051178,-1 11:30919845,8172945,-1 12:32945515,10516378,-1 13:27586526,3963786,-1 14:14818787,12542886,-1 15:30711688,9571115,-1; pocketed \n" +
        "shot 2: start 0:25827003,10218206,-1 1:26479357,8887590,-1 2:27123372,10594430,-1 3:27794745,8815100,-1 4:28766631,7869355,-1 5:28324863,11390964,-1 6:28250635,9768878,-1 7:29491200,8978432,-1 8:29491200,10551296,-1 9:30024614,7064433,-1 10:29665075,12020923,-1 11:30792148,8304055,-1 12:30736384,11272192,-1 13:31553371,4440814,-1 14:27209858,15323995,-1 15:30736384,9764864,-1; ticks 189; end 0:21387122,9404160,-1 1:25439192,12881662,-1 2:27283062,10654071,-1 3:27794745,8815100,-1 4:28766631,7869355,-1 5:28417487,11600699,-1 6:28250635,9768878,-1 7:29491200,8978432,-1 8:29491200,10551296,-1 9:30024614,7064433,-1 10:30645718,13424567,-1 11:30792148,8304055,-1 12:31209570,10993877,-1 13:31553371,4440814,-1 14:27209858,15323995,-1 15:30731927,9748756,-1; pocketed \n";
}
