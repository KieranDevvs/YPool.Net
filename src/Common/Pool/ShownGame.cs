using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>
/// The game at a table as a screen shows it: how it stands by the rules, and the balls, which the <see cref="Engine"/> moves
/// while a shot is on. The rules themselves are the proved code's (<see cref="PoolRules"/>, <see cref="Placing"/>).
/// </summary>
public sealed class ShownGame
{
    /// <param name="settings">What the table was opened with.</param>
    /// <param name="handler">Is told as the balls move.</param>
    public ShownGame(TableSettings settings, IPoolEngineHandler handler)
    {
        Settings = settings;
        Rules = TableRules.NoGame(settings);
        Engine = new PoolEngine(handler);
        Engine.Initialize(PoolBall.SetFor(settings.Kind));
        Engine.Load(TablePlay.Opened(settings), default, BallPositionKind.Placed, false);
    }

    /// <summary>A game as it was just before a shot.</summary>
    public ShownGame(ShotTable table, IPoolEngineHandler handler)
        : this(table.Settings, handler)
    {
        Rules = table.Rules;
        Engine.Load(table.Balls, table.Rail, BallPositionKind.Placed, false);
    }

    public TableSettings Settings { get; }

    /// <summary>The game by its own rules.</summary>
    public RulesState Rules { get; set; }

    public PoolEngine Engine { get; }

    public PoolBall[] Balls => Engine.Balls;

    public bool Training => Settings.Training;

    public bool IsNineBall => Settings.Kind == GameKind.NineBall;

    /// <summary>A game is on, and both tables have confirmed its start.</summary>
    public bool Running => Rules.Phase is not (RulesPhase.Over or RulesPhase.Confirming);

    public RulesPhase Phase => Rules.Phase;

    public bool IsAiming => Rules.Phase == RulesPhase.Aiming;

    /// <summary>The seat whose shot it is.</summary>
    public int Turn => Rules.Turn;

    /// <summary>Seat 0's group.</summary>
    public BallGroup Group0 => Rules.Group0;

    public bool BallInHand => Training || Rules.BallInHand;

    /// <summary>The pocket called for the 8, or -1 when none is to be.</summary>
    public int CalledPocket => Rules.CalledPocket;

    /// <summary>9-ball: the lowest ball on the table, which must be hit first. Otherwise -1.</summary>
    public int TargetBall
    {
        get
        {
            for (var ball = 1; IsNineBall && !Training && ball < Balls.Length; ball++)
            {
                if (BallSet.Has(Rules.OnTable, ball))
                {
                    return ball;
                }
            }

            return -1;
        }
    }

    /// <summary>The table as it is, between two shots.</summary>
    public ShotTable Save() => new(Settings, Rules, Engine.Now, Engine.RailState);

    /// <summary>The shooter may strike this ball: the cue ball, or any in training.</summary>
    public bool MayStrike(int ball) => Training || ball == PoolRules.CueBall;

    /// <summary>The shooter may put this ball somewhere else.</summary>
    public bool MayMove(int ball) => BallSet.Has(PoolRules.Movable(Rules), ball);

    /// <summary>Seat <paramref name="seat"/> may put a ball at (x, y) now.</summary>
    public bool MayPlace(int seat, int ball, Fixed x, Fixed y) =>
        PoolRules.MayPlace(Rules, seat, ball) && Placing.IsAllowed(Engine.Now.Balls, ball, new Vec(x.Raw, y.Raw), IsBehindLine);

    /// <summary>The cue ball must stay behind the line: the shot is a break.</summary>
    public bool IsBehindLine => !Training && BetweenShots.IsUntouched(Engine.Now.Balls, Engine.Now.Racked, PoolRules.CueBall);
}
