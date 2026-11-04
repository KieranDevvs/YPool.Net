using Microsoft.Extensions.Configuration;

namespace YPool.Server.Rooms;

/// <summary>Game server settings (section <c>Server</c> in appsettings.json).</summary>
public sealed class ServerOptions
{
    public const string Section = "Server";

    /// <summary>TCP port for the legacy protocol.</summary>
    public int Port { get; set; } = 11998;

    /// <summary>Address to listen on (default: all interfaces).</summary>
    public string BindAddress { get; set; } = "0.0.0.0";

    /// <summary>
    /// When set, clients must report this SHA-256 (the original server compared it with the published client.jar).
    /// Empty disables the check.
    /// </summary>
    public string RequiredClientHash { get; set; } = "";

    /// <summary>Room protocol version sent to clients (the original pool server's: "t").</summary>
    public string RoomVersion { get; set; } = "t";

    /// <summary>Table protocol version sent to clients (the original pool server's: "i").</summary>
    public string TableVersion { get; set; } = "i";

    internal static void Bind(ServerOptions options, IConfiguration section)
    {
        options.Port = SettingsBinding.Integer(section, nameof(Port), options.Port);
        options.BindAddress = SettingsBinding.Text(section, nameof(BindAddress), options.BindAddress);
        options.RequiredClientHash = SettingsBinding.Text(section, nameof(RequiredClientHash), options.RequiredClientHash);
        options.RoomVersion = SettingsBinding.Text(section, nameof(RoomVersion), options.RoomVersion);
        options.TableVersion = SettingsBinding.Text(section, nameof(TableVersion), options.TableVersion);
    }
}
