namespace YPool.Client.Room;

/// <summary>Which form the login dialog shows.</summary>
public enum LoginMode
{
    SignIn,
    Register,
    ChangePassword,

    /// <summary>Another password with the account's recovery code.</summary>
    ResetPassword,

    /// <summary>The account's new recovery code, for the player to write down.</summary>
    RecoveryCode,
}
