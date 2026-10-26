namespace YPool.Data;

/// <summary>Outcome codes of the legacy <c>login.Login</c> methods (the web endpoints map them to messages).</summary>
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
    Error = -1,
}
