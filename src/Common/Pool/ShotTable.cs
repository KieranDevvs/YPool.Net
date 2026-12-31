using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>A table between two shots: all that the next one goes by. Played from here, a shot goes just as it went.</summary>
/// <param name="Settings">What the table was opened with.</param>
/// <param name="Rules">The game by its own rules.</param>
/// <param name="Balls">The balls, at rest, where they were racked, and how the break's power varies.</param>
/// <param name="Rail">The potted balls.</param>
public sealed record ShotTable(TableSettings Settings, RulesState Rules, TableBalls Balls, RailState Rail)
{
    /// <summary>"8-ball", "9-ball", "training" or "9-ball training".</summary>
    public string GameType => (Settings.Kind == GameKind.NineBall, Settings.Training) switch
    {
        (true, true) => "9-ball training",
        (false, true) => "training",
        (true, false) => "9-ball",
        _ => "8-ball",
    };

    /// <summary>What the rules make of a shot from here.</summary>
    /// <param name="strike">How it was struck.</param>
    /// <param name="balls">The balls, come to rest.</param>
    public Judgement Judge(StrikeInfo strike, in TableBalls balls) => PoolRules.Judge(
        Rules with { Phase = RulesPhase.Moving, Turn = strike.Turn, Break = BetweenShots.IsUntouched(Balls.Balls, Balls.Racked, strike.Index) },
        TablePlay.ShotOf(balls));
}
