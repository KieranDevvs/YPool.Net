using YPool.Common.Protocol.Messages;

namespace YPool.Client.Core.Room;

/// <summary>Credentials for the game server, as issued by the account endpoints.</summary>
/// <param name="Cookie">Legacy <c>cookie</c>, <c>id=&lt;name&gt;</c>.</param>
/// <param name="SessionToken">Legacy <c>ycookie</c>.</param>
public sealed record GameCredentials(string Cookie, string SessionToken)
{
    /// <summary>Which login this one carries on from (<see cref="ClientMessage.Login"/>); 0 when the player themself goes into the room.</summary>
    public long CarriesOn { get; init; }

    /// <summary>The number this screen has drawn for itself (<see cref="ClientMessage.Login"/>).</summary>
    public long Screen { get; init; }

    public static GameCredentials For(string name, string sessionToken) => new($"id={name}", sessionToken);
}
