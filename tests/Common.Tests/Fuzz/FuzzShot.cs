using System.Linq;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Tests.Fuzz;

/// <summary>
/// One fuzzed shot as plain data: where the balls are (on the table, or off it in a pocket), the cue tip and the
/// spin. <see cref="Apply"/> sets it up on a fresh table, so a shot is played the same however it's reached.
/// </summary>
public sealed class FuzzShot
{
    public const int BallCount = 16;

    /// <summary>The game the fuzzer plays (training: one player, no rules in the way of any shot).</summary>
    private static readonly TableSettings Settings = new(GameKind.EightBall, Training: true, Rated: false, Timer: 0, Forfeits: true);

    /// <summary>The balls off the table are in this pocket.</summary>
    private const int Pocket = 0;

    public required long Seed { get; init; }

    public required long Number { get; init; }

    public required FuzzScenario Scenario { get; init; }

    /// <summary>The balls' centres (16.16).</summary>
    public required int[] X { get; init; }

    public required int[] Y { get; init; }

    /// <summary>Off the table: the ball is in its pocket's slot.</summary>
    public required bool[] Off { get; init; }

    /// <summary>Where the cue tip is on the table (16.16).</summary>
    public required Vec CueTip { get; init; }

    public required Vec English { get; init; }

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
    public ShownGame NewTable()
    {
        var game = BlankTable();
        Apply(game);

        return game;
    }

    /// <summary>A fresh table, ready for a shot to be set up on it (<see cref="Apply"/>).</summary>
    public static ShownGame BlankTable() => new(Settings, new NullEngineHandler());

    /// <summary>Puts the balls where this shot has them (those off the table into the first pocket).</summary>
    public void Apply(ShownGame game)
    {
        var places = new BallPosition[BallCount];

        for (var ball = 0; ball < BallCount; ball++)
        {
            places[ball] = Off[ball] ? Potted(ball) : new BallPosition(ball, Fixed.FromRaw(X[ball]), Fixed.FromRaw(Y[ball]), -1);
        }

        game.Engine.Settle(places);
    }

    /// <summary>Puts every ball but the cue ball in the first pocket.</summary>
    public static void PotTheRest(ShownGame game) => game.Engine.Settle([.. Enumerable.Range(1, BallCount - 1).Select(Potted)]);

    private static BallPosition Potted(int ball)
    {
        var centre = Pockets.Centre(Pocket);

        return new BallPosition(ball, Fixed.FromRaw(centre.X), Fixed.FromRaw(centre.Y), Pocket);
    }

    /// <summary>Strikes the cue ball, however hard: a break's pull is longer than a player's controls go.</summary>
    public void Strike(ShownGame game) => game.Engine.Strike(0, new Aim(
        new Vec(CueTip.X - game.Balls[0].X.Raw, CueTip.Y - game.Balls[0].Y.Raw),
        English,
        Aiming.NoBall,
        default), draw: 0);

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
