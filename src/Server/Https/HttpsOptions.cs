using System;
using System.IO;
using System.Net;
using Microsoft.Extensions.Configuration;

namespace YPool.Server.Https;

/// <summary>Encryption (section <c>Https</c> in appsettings.json): the web side on a port of its own, and the game port.</summary>
public sealed class HttpsOptions
{
    public const string Section = "Https";

    /// <summary>Serve the web side over HTTPS too, and the game port over TLS.</summary>
    public bool Enabled { get; set; }

    /// <summary>The port for HTTPS, the same on the router. 443 is the one browsers use when an address has none.</summary>
    public int Port { get; set; } = 443;

    /// <summary>What players connect to: a domain name or a public IP address. Empty: the router's public address, if UPnP finds it out.</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// Get a certificate that browsers trust from Let's Encrypt, and renew it. True says that you agree to its subscriber agreement
    /// (https://letsencrypt.org/repository/). It has to reach this server at port 80 of <see cref="Name"/>.
    /// </summary>
    public bool AcceptLetsEncryptTerms { get; set; }

    /// <summary>Where the keys and certificates are kept. Empty: next to the default SQLite database, in the user's application data.</summary>
    public string Folder { get; set; } = "";

    /// <summary>Where certificates are ordered (ACME). For trying it out: https://acme-staging-v02.api.letsencrypt.org/directory.</summary>
    public string Directory { get; set; } = "https://acme-v02.api.letsencrypt.org/directory";

    internal string FolderPath => Folder.Length > 0
        ? Path.GetFullPath(Folder, AppContext.BaseDirectory)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "YPool", "https");

    internal static void Bind(HttpsOptions options, IConfiguration section)
    {
        options.Enabled = SettingsBinding.Switch(section, nameof(Enabled), options.Enabled);
        options.Port = SettingsBinding.Integer(section, nameof(Port), options.Port);
        options.Name = NameOf(SettingsBinding.Text(section, nameof(Name), options.Name));
        options.AcceptLetsEncryptTerms = SettingsBinding.Switch(section, nameof(AcceptLetsEncryptTerms), options.AcceptLetsEncryptTerms);
        options.Folder = SettingsBinding.Text(section, nameof(Folder), options.Folder);
        options.Directory = SettingsBinding.Text(section, nameof(Directory), options.Directory);
    }

    /// <summary>A name as certificates have it: small letters, and other scripts in their ASCII form.</summary>
    private static string NameOf(string name)
    {
        name = name.Trim().TrimEnd('.');

        return name.Length == 0 || IPAddress.TryParse(name, out _) ? name : new System.Globalization.IdnMapping().GetAscii(name).ToLowerInvariant();
    }
}
