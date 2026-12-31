using System.Linq;
using Xunit;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests.Original;

/// <summary>
/// Every shot of the recorded sessions, played by the frozen original from the strike the server relayed, stops exactly where the
/// server's balls stopped: the copy is still the physics these games were played on.
/// </summary>
public class RecordedSessionTests
{
    [Theory]
    [InlineData(Capture.ReferenceSession, 1, 10)]
    [InlineData(Capture.ReferenceSession, 2, 10)]
    [InlineData("csharp_session_20261025_113444", 2, 21)]
    [InlineData("csharp_session_20261025_114339", 1, 14)]
    [InlineData("csharp_session_20261025_114339", 2, 14)]
    public void TheOriginalPlaysEveryShotAsRecorded(string session, int connection, int count)
    {
        var shots = OriginalTable.Play(session, connection).SelectMany(table => table.Shots).ToList();
        Assert.Equal(count, shots.Count);
        Assert.All(shots, shot => Assert.Equal(shot.Server, shot.Own));
    }
}
