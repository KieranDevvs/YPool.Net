using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Table;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Tests;

/// <summary>
/// The table's collision sounds: the hits counted during one 15 ms tick play one sound at the end of the tick,
/// chosen by priority (pocket, ball, cue, soft ball, cushion), and only when the table's sound is on.
/// </summary>
[Collection("windows")]
public sealed class PoolSoundTests : IAsyncLifetime
{
    private const string Pocket = "yog/resource/pool/pocket.au";
    private const string Ball = "yog/resource/pool/ball.au";
    private const string Cue = "yog/resource/pool/cue.au";
    private const string SoftBall = "yog/resource/pool/ball-soft.au";
    private const string Cushion = "yog/resource/pool/cushion.au";

    private readonly List<string> _played = [];
    private LiveRoom _room = null!;

    public async ValueTask InitializeAsync()
    {
        _room = await LiveRoom.StartAsync(("alice", "ta"));
        ClientPlatform.PlaySound = path =>
        {
            if (path.StartsWith("yog/resource/pool/", System.StringComparison.Ordinal))
            {
                _played.Add(path);
            }
        };
    }

    public async ValueTask DisposeAsync()
    {
        ClientPlatform.PlaySound = null;
        await _room.DisposeAsync();
    }

    /// <summary>A table window with its sound on; the test then drives its ticks by hand.</summary>
    private (RoomApplet Applet, PoolTableWindow Window) Open(PumpedContext context)
    {
        var applet = _room.SignIn(context, "alice", "ta");
        var window = _room.OpenTable(context, applet, training: true);
        window.SoundCheckBox.SetChecked(true);
        _played.Clear();

        return (applet, window);
    }

    /// <summary>The collisions of one tick, then the tick.</summary>
    private static void Tick(PoolTableWindow window, params int[] kinds)
    {
        foreach (var kind in kinds)
        {
            ((IPoolAreaHandler)window).HandleCollision((CollisionKind)kind);
        }

        window.HandleTimer(ClientTime.NowMilliseconds);
    }

    public static TheoryData<int[], string?> Hits => new()
    {
        { [0], Ball },
        { [1], SoftBall },
        { [2], Cushion },
        { [3], Cue },
        { [4], Pocket },
        { [2, 1], SoftBall },
        { [2, 1, 3], Cue },
        { [1, 3, 0], Ball },
        { [2, 2, 1, 1, 3, 0, 4], Pocket },
        { [4, 0, 3, 1, 2], Pocket },
        { [7], null },
        { [-1, 9], null },
        { [], null },
    };

    [Theory]
    [MemberData(nameof(Hits))]
    public void OneSoundPerTickByPriority(int[] kinds, string? sound) => PumpedContext.Run(context =>
    {
        var (_, window) = Open(context);

        Tick(window, kinds);

        Assert.Equal(sound is null ? [] : [sound], _played);
    });

    [Fact]
    public void TheCountsStartAgainEveryTick() => PumpedContext.Run(context =>
    {
        var (_, window) = Open(context);

        Tick(window, 4);
        Tick(window);
        Tick(window, 2);
        Tick(window, 1, 2);
        Tick(window);

        Assert.Equal([Pocket, Cushion, SoftBall], _played);
    });

    [Fact]
    public void NothingPlaysWithTheTablesSoundOffAndTheHitsAreForgotten() => PumpedContext.Run(context =>
    {
        var (_, window) = Open(context);
        window.SoundCheckBox.SetChecked(false);

        Tick(window, 4, 0);
        Assert.Empty(_played);

        // Hits from a tick with the sound off don't carry over.
        window.SoundCheckBox.SetChecked(true);
        Tick(window);
        Tick(window, 2);
        Assert.Equal([Cushion], _played);
    });

    [Fact]
    public void NothingPlaysWithTheRoomMuted() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context);
        applet.SoundOn = false;

        Tick(window, 0);
        Assert.Empty(_played);

        applet.SoundOn = true;
        Tick(window, 0);
        Assert.Equal([Ball], _played);
    });
}
