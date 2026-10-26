namespace YPool.Server.Upnp;

/// <summary>A port the server asks the router to forward (the same port outside and in).</summary>
/// <param name="Port">The port.</param>
/// <param name="Purpose">"game" (the game protocol) or "web" (HTTP: accounts, the browser client, its game socket).</param>
public sealed record PortForward(int Port, string Purpose);
