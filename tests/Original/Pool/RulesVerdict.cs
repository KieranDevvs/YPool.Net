namespace YPool.Original.Pool;

/// <summary>What the rules decide at the end of a shot.</summary>
public enum RulesVerdict
{
    /// <summary>Play goes on (the turn may change).</summary>
    Continue = 0,
    GameOver = 1,

    /// <summary>The shooter must choose a group.</summary>
    ChooseGroup = 2,
}
