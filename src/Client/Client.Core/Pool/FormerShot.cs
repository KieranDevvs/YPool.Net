using System.Collections.Generic;
using System.Linq;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Core.Room;

/// <summary>
/// The table before a shot as the recorder's files held it up to version 2: the values of the old engine and the old rules, by
/// name, without those that were 0. Some names changed in time.
/// </summary>
/// <param name="properties">The table's properties, as the old protocol had them.</param>
/// <param name="values">The values.</param>
internal sealed class FormerShot(IReadOnlyDictionary<string, string> properties, IReadOnlyDictionary<string, long> values)
{
    private const int EightBallCount = 16;
    private const int NineBallCount = 10;
    private readonly GameKind _kind = properties.ContainsKey("nineBallGame") ? GameKind.NineBall : GameKind.EightBall;

    public ShotTable Read()
    {
        var balls = new ShownGame(new TableSettings(_kind, true, false, 0, false), new NullEngineHandler()).Engine.Now;
        var now = balls.Balls;
        var racked = balls.Racked;
        var onTable = BallSet.None;

        for (var ball = 0; ball < (_kind == GameKind.NineBall ? NineBallCount : EightBallCount); ball++)
        {
            var pocket = Value($"ball[{ball}].PocketIndex");
            now[ball] = pocket < 0 ? WholeShot.Resting(Place(ball, "X", "Y")) : WholeShot.Resting(Pockets.Centre(pocket)) with { Pocket = pocket };
            racked[ball] = WholeShot.Resting(Place(ball, "X0", "Y0"));
            onTable = pocket < 0 ? BallSet.Either(onTable, BallSet.Only(ball)) : onTable;
        }

        return new ShotTable(ReadSettings(), ReadRules(onTable), balls with { Balls = now, Racked = racked, Deal = balls.Deal with { Power = Value("game.BreakPowerDraw") } }, ReadRail(now));
    }

    private TableSettings ReadSettings()
    {
        var training = properties.ContainsKey("training");
        var timer = !training && int.TryParse(properties.GetValueOrDefault("timer"), out var seconds) && seconds > 0 ? seconds : 0;

        return new TableSettings(_kind, training, !training && properties.ContainsKey("rd"), timer, !properties.ContainsKey("ff"));
    }

    private RulesState ReadRules(uint onTable) => PoolRules.Start(_kind, properties.ContainsKey("training"), 0) with
    {
        Phase = RulesPhase.Aiming,
        Turn = Value("game.Turn"),
        Group0 = (BallGroup)Value("game.Group0", "game.Type0"),
        BallInHand = Value("game.InitialAimState", "game.AimStateInit") != 0,
        CalledPocket = Value("game.SelectedSlotIndex"),
        Fouls0 = Value("rules.Fouls0"),
        Fouls1 = Value("rules.Fouls1"),
        OnTable = onTable,
    };

    /// <summary>The potted balls lay on the rail one against the other, the first one furthest to the right.</summary>
    private RailState ReadRail(Balls balls)
    {
        var line = default(RailLine);
        var count = 0;

        foreach (var ball in Enumerable.Range(0, Table.Count).Where(ball => balls[ball].Pocket is >= 0 and < Pockets.Count).OrderByDescending(ball => Value($"ball[{ball}].X")))
        {
            line[count] = new RailBall(ball, Rail.PlaceOf(count));
            count++;
        }

        return new RailState(line, count, default, 0, 0);
    }

    private Vec Place(int ball, string x, string y) => new(Value($"ball[{ball}].{x}"), Value($"ball[{ball}].{y}"));

    private int Value(string name, string formerName = "") => (int)(values.TryGetValue(name, out var value) ? value : values.GetValueOrDefault(formerName));
}
