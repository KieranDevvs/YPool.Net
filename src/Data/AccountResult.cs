namespace YPool.Data;

/// <summary>Outcome codes of the account operations (the web endpoints map them to messages).</summary>
public enum AccountResult
{
    Ok = 0,
    InvalidName = 1,
    InvalidPassword = 2,
    UnknownUser = 3,
    WrongPassword = 4,
    ConfirmationPending = 5,
    Disabled = 6,
    NameTaken = 7,

    /// <summary>A new password shorter than <see cref="PasswordRules.MinLength"/>.</summary>
    PasswordTooShort = 8,

    /// <summary>A new password longer than <see cref="PasswordRules.MaxLength"/>.</summary>
    PasswordTooLong = 9,

    /// <summary>A new password that is among the first anybody would try.</summary>
    PasswordTooEasy = 10,

    /// <summary>No such account, no recovery code for it, or another one.</summary>
    WrongRecoveryCode = 11,
    Error = -1,
}
