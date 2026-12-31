namespace YPool.Common.Pool.Kernel;

/// <summary>What a hand on the controls is doing: the mouse with one of its buttons down, or a finger.</summary>
public enum Grip
{
    /// <summary>Nobody has hold of it.</summary>
    None,

    /// <summary>The mouse has the cue, which lies towards the pointer.</summary>
    Point,

    /// <summary>A finger turns the cue round the ball.</summary>
    Turn,

    /// <summary>The cue is being pulled back by a drag along it.</summary>
    Pull,

    /// <summary>A finger on the power bar pulls it.</summary>
    Bar,

    /// <summary>The spin mark is being moved.</summary>
    Spin,

    /// <summary>A ball is being carried.</summary>
    Carry,

    /// <summary>A finger is on the cue, and hasn't moved far enough to say whether it turns or pulls it.</summary>
    OnCue,

    /// <summary>A finger that can only tap.</summary>
    Tap,
}
