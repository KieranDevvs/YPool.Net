using Microsoft.Extensions.Configuration;

namespace YPool.Server.Upnp;

/// <summary>Automatic port forwarding on the router (section <c>Upnp</c> in appsettings.json).</summary>
public sealed class UpnpOptions
{
    public const string Section = "Upnp";

    /// <summary>Ask the router (UPnP) to forward the server's ports, so players outside the network can connect.</summary>
    public bool Enabled { get; set; }

    /// <summary>Forward the web port too (sign-in, the browser client and its game socket), not just the game port.</summary>
    public bool ForwardWebPort { get; set; } = true;

    /// <summary>
    /// How long the router keeps each forwarding, a week at most; the server renews it at half that. 0: until removed (it is still asked for
    /// again every half an hour, as a router that has been started again may have forgotten it).
    /// </summary>
    public int LeaseMinutes { get; set; } = 60;

    /// <summary>How long to wait for the router to answer the search.</summary>
    public int DiscoverySeconds { get; set; } = 3;

    /// <summary>Where the search is sent: the SSDP multicast address, or one router's address (e.g. <c>192.168.1.1:1900</c>).</summary>
    public string SearchAddress { get; set; } = "239.255.255.250:1900";

    /// <summary>
    /// The router's device description (e.g. <c>http://192.168.1.1:5000/rootDesc.xml</c>), for a router the search
    /// doesn't find: the search is skipped. Empty: search.
    /// </summary>
    public string DescriptionAddress { get; set; } = "";

    /// <summary>The forwardings' description on the router (followed by "game" or "web").</summary>
    public string Description { get; set; } = "YPool";

    internal static void Bind(UpnpOptions options, IConfiguration section)
    {
        options.Enabled = SettingsBinding.Switch(section, nameof(Enabled), options.Enabled);
        options.ForwardWebPort = SettingsBinding.Switch(section, nameof(ForwardWebPort), options.ForwardWebPort);
        options.LeaseMinutes = SettingsBinding.Integer(section, nameof(LeaseMinutes), options.LeaseMinutes);
        options.DiscoverySeconds = SettingsBinding.Integer(section, nameof(DiscoverySeconds), options.DiscoverySeconds);
        options.SearchAddress = SettingsBinding.Text(section, nameof(SearchAddress), options.SearchAddress);
        options.DescriptionAddress = SettingsBinding.Text(section, nameof(DescriptionAddress), options.DescriptionAddress);
        options.Description = SettingsBinding.Text(section, nameof(Description), options.Description);
    }
}
