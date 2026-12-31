using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using YPool.Original.Numerics;
using YPool.Original.Pool;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests.Original;

/// <summary>A shot of one of the shot recorder's first files (baselines/shots), for the original's physics: exactly as it was recorded.</summary>
internal sealed class OriginalShot
{
    private readonly JsonElement _shot;

    private OriginalShot(JsonElement shot) => _shot = shot;

    /// <summary>The shots of a file, by number.</summary>
    public static Dictionary<int, OriginalShot> Load(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(TestData.PathOf("shots", file)));

        return document.RootElement.GetProperty("shots").EnumerateArray()
            .ToDictionary(shot => shot.GetProperty("number").GetInt32(), shot => new OriginalShot(shot.Clone()));
    }

    /// <summary>A game in the state before the shot.</summary>
    public PoolGame Before()
    {
        var properties = _shot.GetProperty("properties").EnumerateObject().ToDictionary(property => property.Name, property => property.Value.GetString()!);
        var game = new PoolGame(new PoolContext(() => 0.0));
        game.Initialize(properties, new NullPoolHandler(), _shot.GetProperty("seats").GetInt32());
        game.Setup();
        PoolSnapshot.Restore(game, _shot.GetProperty("stateBefore").EnumerateObject().ToDictionary(value => value.Name, value => value.Value.GetInt64()), missingAsZero: true);

        return game;
    }

    public bool Strike(PoolGame game)
    {
        var strike = _shot.GetProperty("strike");
        var struck = game.DoStrike(strike.GetProperty("turn").GetInt32(), strike.GetProperty("ball").GetInt32(), Point(strike, "cueTip"), Point(strike, "english"),
            Point(strike, "firstContactHint"), strike.GetProperty("hintBall").GetInt32());
        game.Engine.Active = true;

        return struck;
    }

    private static YIPoint Point(JsonElement strike, string name)
    {
        var point = strike.GetProperty(name);

        return new YIPoint(Fixed.FromRaw(point.GetProperty("rawX").GetInt32()), Fixed.FromRaw(point.GetProperty("rawY").GetInt32()));
    }
}
