namespace YPool.Client.Pool;

/// <summary>The cue-control defaults of Java <c>y.po.YahooPoolTable</c> (<c>DEFAULT_CUE_*</c>).</summary>
public static class PoolTableDefaults
{
    /// <summary>Java <c>DEFAULT_CUE_TAP_UNITS</c>: one arrow-key tap turns the cue by this many 0.00025 rad units.</summary>
    public const int CueTapUnits = 8;

    /// <summary>Java <c>DEFAULT_CUE_MAX_UNITS</c>: the fastest a held arrow key turns it.</summary>
    public const int CueMaxUnits = 8;

    /// <summary>Java <c>DEFAULT_CUE_ACCEL_DELAY_MS</c>.</summary>
    public const int CueAccelerationDelayMilliseconds = 500;

    /// <summary>Java <c>DEFAULT_CUE_ACCEL_RAMP_MS</c>.</summary>
    public const int CueAccelerationRampMilliseconds = 900;
}
