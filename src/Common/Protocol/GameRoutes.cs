namespace YPool.Common.Protocol;

/// <summary>The web server's game endpoint: the game protocol over a WebSocket, for the browser client.</summary>
public static class GameRoutes
{
    /// <summary>Relative, so it can be resolved against the web server's address (with <c>ws:</c> or <c>wss:</c>).</summary>
    public const string Socket = "game";
}
