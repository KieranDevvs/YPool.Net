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

    /// <summary>How many game connections may be open at once. 0: no limit. The web port takes <see cref="WebConnections"/> times as many.</summary>
    public int MaxConnections { get; set; } = 1000;

    /// <summary>
    /// How many of them from one address, and how many new ones from it within a minute. 0: no limit. Everybody behind one router, such as
    /// a school, has the same address, and so has everybody who comes through a proxy.
    /// </summary>
    public int MaxConnectionsPerAddress { get; set; } = 200;

    /// <summary>
    /// How many wrong passwords may come from one address in an hour, for whatever accounts. 0: no limit. (Ten for one account, then one every
    /// three minutes, is the limit whatever this says.)
    /// </summary>
    public int MaxWrongPasswordsPerAddress { get; set; } = 100;

    /// <summary>How many new accounts one address may make in an hour. 0: no limit.</summary>
    public int MaxNewAccountsPerAddress { get; set; } = 30;

    /// <summary>A browser opens several connections to the web port to load the game, and keeps them for a while.</summary>
    internal const int WebConnections = 5;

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

    /// <summary><paramref name="path"/> made absolute against <paramref name="root"/> (empty stays empty).</summary>
    internal static string Resolve(string path, string root) => path.Length == 0 ? path : System.IO.Path.GetFullPath(path, root);

    internal static void Bind(ServerOptions options, IConfiguration section)
    {
        options.Port = SettingsBinding.Integer(section, nameof(Port), options.Port);
        options.BindAddress = SettingsBinding.Text(section, nameof(BindAddress), options.BindAddress);
        options.CertificatePath = SettingsBinding.Text(section, nameof(CertificatePath), options.CertificatePath);
        options.CertificateKeyPath = SettingsBinding.Text(section, nameof(CertificateKeyPath), options.CertificateKeyPath);
        options.CertificatePassword = SettingsBinding.Text(section, nameof(CertificatePassword), options.CertificatePassword);
        options.RequiredClientHash = SettingsBinding.Text(section, nameof(RequiredClientHash), options.RequiredClientHash);
        options.MaxConnections = SettingsBinding.Integer(section, nameof(MaxConnections), options.MaxConnections);
        options.MaxConnectionsPerAddress = SettingsBinding.Integer(section, nameof(MaxConnectionsPerAddress), options.MaxConnectionsPerAddress);
        options.MaxWrongPasswordsPerAddress = SettingsBinding.Integer(section, nameof(MaxWrongPasswordsPerAddress), options.MaxWrongPasswordsPerAddress);
        options.MaxNewAccountsPerAddress = SettingsBinding.Integer(section, nameof(MaxNewAccountsPerAddress), options.MaxNewAccountsPerAddress);
    }
}
