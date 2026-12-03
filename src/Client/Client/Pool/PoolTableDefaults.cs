namespace YPool.Client.Pool;

/// <summary>The pool table's cue-control defaults.</summary>
public static class PoolTableDefaults
{
    /// <summary>One arrow-key tap turns the cue by this many 0.00025 rad units.</summary>
    public const int CueTapUnits = 8;

    /// <summary>The fastest a held arrow key turns it.</summary>
    public const int CueMaxUnits = 8;

    public const int CueAccelerationDelayMilliseconds = 500;

    public const int CueAccelerationRampMilliseconds = 900;
}
