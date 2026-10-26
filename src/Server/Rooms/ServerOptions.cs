namespace YPool.Server.Rooms;

/// <summary>Game server settings (section <c>Server</c> in appsettings.json).</summary>
public sealed class ServerOptions
{
    public const string Section = "Server";

    /// <summary>TCP port for the legacy protocol (Java <c>newyahoo.port.pool</c>).</summary>
    public int Port { get; set; } = 11998;

    /// <summary>Address to listen on (default: all interfaces).</summary>
    public string BindAddress { get; set; } = "0.0.0.0";

    /// <summary>
    /// When set, clients must report this SHA-256 (the Java server compared it with the published client.jar).
    /// Empty disables the check.
    /// </summary>
    public string RequiredClientHash { get; set; } = "";

    /// <summary>Room protocol version sent to clients (Java pool: "t").</summary>
    public string RoomVersion { get; set; } = "t";

    /// <summary>Table protocol version sent to clients (Java pool: "i").</summary>
    public string TableVersion { get; set; } = "i";
}
