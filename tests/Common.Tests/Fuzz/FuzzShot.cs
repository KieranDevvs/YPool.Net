using System.Collections.Generic;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// One fuzzed shot as plain data: where the balls are (on the table, or off it in a pocket), the cue tip and the
/// spin. <see cref="Apply"/> sets it up on a fresh table, so a shot is played the same however it's reached.
/// </summary>
public sealed class FuzzShot
{
    public const int BallCount = 16;

    /// <summary>The game the fuzzer plays (training: one player, no rules in the way of any shot).</summary>
    public static readonly IReadOnlyDictionary<string, string> Properties = new Dictionary<string, string> { ["training"] = "1" };

    public required long Seed { get; init; }

    public required long Number { get; init; }

    public required FuzzScenario Scenario { get; init; }

    /// <summary>The balls' centres (16.16).</summary>
    public required int[] X { get; init; }

    public required int[] Y { get; init; }

    /// <summary>Off the table: the ball is in its pocket's slot.</summary>
    public required bool[] Off { get; init; }

    public required YIPoint CueTip { get; init; }

    public required YIPoint English { get; init; }

    /// <summary>
    /// The shot this one was varied from, at the root of its line (a real game's shot, or a made-up one that came
    /// near a limit: <see cref="ShotVariation"/>), or null for one made up from its seed and number alone. A varied
    /// shot can't be made again from its number: a failing one is saved whole.
    /// </summary>
    public string? From { get; init; }

    /// <summary>What a line of varied shots is known by: its root.</summary>
    public string Root => From ?? $"seed {Seed} shot {Number}";

    /// <summary>The same shot with one more ball taken off the table (for shrinking a failure to its smallest form).</summary>
    public FuzzShot Without(int ball)
    {
        var off = (bool[])Off.Clone();
        off[ball] = true;

        return new FuzzShot
        {
            Seed = Seed,
            Number = Number,
            Scenario = Scenario,
            X = X,
            Y = Y,
            Off = off,
            CueTip = CueTip,
            English = English,
            From = From,
        };
    }

    /// <summary>A fresh table with the balls where this shot has them, ready for the strike.</summary>
    public PoolGame NewTable()
    {
        var game = BlankTable();
        Apply(game);

        return game;
    }

    /// <summary>A fresh table, ready for a shot to be set up on it (<see cref="Apply"/>).</summary>
    public static PoolGame BlankTable()
    {
        var game = new PoolGame(new PoolContext(() => 0.0));
        game.Initialize(Properties, new NullPoolHandler(), 1);
        game.Setup();
        game.Engine.LogMessages = false;
        game.Running = true;
        game.Turn = 0;
        game.Phase = GamePhase.Aiming;

        return game;
    }

    /// <summary>Puts the balls where this shot has them (those off the table into the first pocket's slot).</summary>
    public void Apply(PoolGame game)
    {
        var pocket = game.Context.Geometry.Pockets[0];

        for (var ball = 0; ball < BallCount; ball++)
        {
            if (Off[ball])
            {
                game.Engine.SetPosition(ball, pocket.X, pocket.Y, pocket.IndexByte);
            }
            else
            {
                game.Engine.SetPosition(ball, Fixed.FromRaw(X[ball]), Fixed.FromRaw(Y[ball]), -1);
            }
        }
    }

    /// <summary>Strikes the cue ball (false: the table wouldn't take the shot).</summary>
    public bool Strike(PoolGame game) => game.DoStrike(0, 0, CueTip.NewCopy(), English.NewCopy(), new YIPoint(), -1);

    /// <summary>The balls on the table.</summary>
    public int OnTable
    {
        get
        {
            var count = 0;

            foreach (var off in Off)
            {
                count += off ? 0 : 1;
            }

            return count;
        }
    }

    public override string ToString() => From is null
        ? $"seed {Seed} shot {Number} ({Scenario}, {OnTable} balls)"
        : $"seed {Seed} shot {Number} ({Scenario}, {OnTable} balls, from {From})";
}
