using Microsoft.Extensions.Configuration;

namespace YPool.Server.Rooms;

/// <summary>Game server settings (section <c>Server</c> in appsettings.json).</summary>
public sealed class ServerOptions
{
    public const string Section = "Server";

    /// <summary>TCP port for the game protocol.</summary>
    public int Port { get; set; } = 11998;

    /// <summary>
    /// The game port's TLS certificate: a PKCS#12 file (<c>.pfx</c>/<c>.p12</c>, with
    /// <see cref="CertificatePassword"/>) or a PEM certificate (with <see cref="CertificateKeyPath"/>). Empty: the web
    /// side's <c>Kestrel:Certificates:Default</c>, if there is one; with neither, the game port speaks plain TCP.
    /// </summary>
    public string CertificatePath { get; set; } = "";

    /// <summary>The PEM private key of <see cref="CertificatePath"/> (empty: in the same file, or a PKCS#12 file).</summary>
    public string CertificateKeyPath { get; set; } = "";

    public string CertificatePassword { get; set; } = "";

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

    /// <summary>When no certificate of its own is set, the game port uses the web side's default certificate.</summary>
    internal static void UseWebCertificate(ServerOptions options, IConfiguration configuration)
    {
        if (options.CertificatePath.Length > 0)
        {
            return;
        }

        var web = configuration.GetSection("Kestrel:Certificates:Default");
        options.CertificatePath = SettingsBinding.Text(web, "Path", "");
        options.CertificateKeyPath = SettingsBinding.Text(web, "KeyPath", "");
        options.CertificatePassword = SettingsBinding.Text(web, "Password", "");
    }

    internal static void Bind(ServerOptions options, IConfiguration section)
    {
        options.Port = SettingsBinding.Integer(section, nameof(Port), options.Port);
        options.BindAddress = SettingsBinding.Text(section, nameof(BindAddress), options.BindAddress);
        options.CertificatePath = SettingsBinding.Text(section, nameof(CertificatePath), options.CertificatePath);
        options.CertificateKeyPath = SettingsBinding.Text(section, nameof(CertificateKeyPath), options.CertificateKeyPath);
        options.CertificatePassword = SettingsBinding.Text(section, nameof(CertificatePassword), options.CertificatePassword);
        options.RequiredClientHash = SettingsBinding.Text(section, nameof(RequiredClientHash), options.RequiredClientHash);
        options.RoomVersion = SettingsBinding.Text(section, nameof(RoomVersion), options.RoomVersion);
        options.TableVersion = SettingsBinding.Text(section, nameof(TableVersion), options.TableVersion);
    }
}
