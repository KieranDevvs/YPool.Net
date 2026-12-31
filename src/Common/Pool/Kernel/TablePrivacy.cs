namespace YPool.Common.Pool.Kernel;

/// <summary>Who may watch a table and sit at it. The values are the wire's.</summary>
public enum TablePrivacy
{
    /// <summary>Anyone may watch and sit.</summary>
    Public = 0,

    /// <summary>Anyone may watch; the host and the invited may sit.</summary>
    Protected = 1,

    /// <summary>The host and the invited may watch and sit.</summary>
    Private = 2,
}
