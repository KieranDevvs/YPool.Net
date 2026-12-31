namespace YPool.Common.Protocol.Messages;

/// <summary>What a change at a table did to the balls, for a screen that shows them.</summary>
public enum BallsNews
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>One was struck: each screen plays the shot itself.</summary>
    Struck,

    /// <summary>They came to rest, and the shot was judged. A screen that is still playing it plays it out first.</summary>
    Stopped,

    /// <summary>They are as this says, there and then, whatever the screen was showing.</summary>
    Now,
}
