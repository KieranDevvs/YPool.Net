namespace YPool.Common.Pool.Kernel;

/// <summary>What the player's screen sends.</summary>
public enum SentKind
{
    Nothing,
    Strike,

    /// <summary>A ball has been put somewhere.</summary>
    PlaceBall,
    CallPocket,

    /// <summary>How the cue and the mark lie, for the other screens.</summary>
    Show,
}
