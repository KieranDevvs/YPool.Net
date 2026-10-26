namespace YPool.Data;

/// <summary>Account status (legacy <c>ids.status</c>).</summary>
public enum AccountStatus : short
{
    /// <summary>Waiting for e-mail confirmation (the legacy web register flow).</summary>
    Pending = 0,
    Active = 1,
    Disabled = 2,
}
