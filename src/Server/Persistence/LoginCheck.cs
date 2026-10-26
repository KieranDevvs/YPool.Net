namespace YPool.Server.Persistence;

public enum LoginCheck
{
    Ok,

    /// <summary>Legacy "Login invalid or not exist".</summary>
    UnknownName,

    /// <summary>Legacy "Invalid login": the session token is wrong or expired.</summary>
    InvalidToken,
}
