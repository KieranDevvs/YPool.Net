namespace YPool.Server.Upnp;

/// <summary>A port the server asks the router to forward.</summary>
/// <param name="Port">The port outside.</param>
/// <param name="Purpose">"game" (the game protocol) or "web" (HTTP: accounts, the browser client, its game socket) or "certificate" (HTTP: for Let's Encrypt).</param>
/// <param name="Inside">The port on this computer, if it is another one.</param>
public sealed record PortForward(int Port, string Purpose, int? Inside = null);
