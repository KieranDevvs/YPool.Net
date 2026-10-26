namespace YPool.Client.Core.Room;

/// <summary>Credentials for the game server, as issued by the account endpoints.</summary>
/// <param name="Cookie">Legacy <c>cookie</c>, <c>id=&lt;name&gt;</c>.</param>
/// <param name="SessionToken">Legacy <c>ycookie</c>.</param>
public sealed record GameCredentials(string Cookie, string SessionToken)
{
    public static GameCredentials For(string name, string sessionToken) => new($"id={name}", sessionToken);
}
