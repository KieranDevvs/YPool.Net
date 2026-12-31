using System.Globalization;
using System.Linq;
using Xunit;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Tests;

public class PoolBallTests
{
    /// <summary>Each ball's group (0 none, 0x400 solids, 0x800 stripes), and which are drawn striped.</summary>
    [Theory]
    [InlineData(GameKind.EightBall, "0:1024:2048:1024:2048:1024:0:1024:1024:2048:2048:1024:2048:1024:2048:2048", "0010100001101011")]
    [InlineData(GameKind.NineBall, "0:0:0:0:0:0:0:0:0:2048", "0000000001")]
    public void EachBallHasItsGroup(GameKind kind, string groups, string stripes)
    {
        var balls = PoolBall.SetFor(kind);

        Assert.Equal(groups, string.Join(":", balls.Select(ball => ((int)ball.Group).ToString(CultureInfo.InvariantCulture))));
        Assert.Equal(stripes, string.Concat(balls.Select(ball => ball.IsStripe ? '1' : '0')));
    }

    /// <summary>The rules have the same groups.</summary>
    [Fact]
    public void TheRulesHaveTheSameGroups() =>
        Assert.All(PoolBall.SetFor(GameKind.EightBall), ball => Assert.Equal(ball.Group != BallGroup.None, BallSet.Has(PoolRules.BallsOf(ball.Group), ball.Index)));
}
