namespace YPool.Data;

/// <summary>Pool rating and record (legacy table <c>pool_profiles</c>).</summary>
public sealed class PoolProfile
{
    public const int InitialRating = 1200;

    public string Name { get; set; } = "";

    public int Rating { get; set; } = InitialRating;

    public int Wins { get; set; }

    public int Losses { get; set; }

    public int Draws { get; set; }

    /// <summary>Positive = consecutive wins, negative = consecutive losses.</summary>
    public int Streak { get; set; }

    public int Aborteds { get; set; }

    public string Ip { get; set; } = "0.0.0.0";

    public Account? Account { get; set; }
}
