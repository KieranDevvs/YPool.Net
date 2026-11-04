using System;
using Microsoft.Extensions.Configuration;

namespace YPool.Server.Http;

/// <summary>The browser client (section <c>WebClient</c> in appsettings.json).</summary>
public sealed class WebClientOptions
{
    public const string Section = "WebClient";

    /// <summary>Serve the published browser client from <see cref="Folder"/> (when it's there).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The address it's served at (default <c>/play</c>: <c>http://server:5080/play/</c>).</summary>
    public string Path { get; set; } = "/play";

    /// <summary>
    /// The published client's files (the folder with <c>index.html</c>). Relative paths are from the server's own
    /// folder. Default: <c>webclient</c> next to the server, where the server's build puts it.
    /// </summary>
    public string Folder { get; set; } = "webclient";

    /// <summary>
    /// The pages allowed to use the account endpoints and the game socket from a browser, as origins
    /// (<c>https://pool.example.com</c>), or <c>*</c> for any. The client served by this server is always allowed.
    /// Requests without an origin (the desktop client) are always allowed. Not set: any origin (the endpoints
    /// carry no cookies, so another site can't act as a signed-in player).
    /// </summary>
    public string[]? AllowedOrigins { get; set; }

    internal static void Bind(WebClientOptions options, IConfiguration section)
    {
        options.Enabled = SettingsBinding.Switch(section, nameof(Enabled), options.Enabled);
        options.Path = SettingsBinding.Text(section, nameof(Path), options.Path);
        options.Folder = SettingsBinding.Text(section, nameof(Folder), options.Folder);
        options.AllowedOrigins = SettingsBinding.TextList(section, nameof(AllowedOrigins), options.AllowedOrigins);
    }

    /// <summary>Whether a page at <paramref name="origin"/> may call the server.</summary>
    public bool AllowsOrigin(string origin) =>
        AllowedOrigins is null || Array.Exists(AllowedOrigins, allowed => allowed == "*" || string.Equals(allowed.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
}
