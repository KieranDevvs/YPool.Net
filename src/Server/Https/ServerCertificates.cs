using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YPool.Server.Rooms;

namespace YPool.Server.Https;

/// <summary>
/// The certificate that the server shows, on the web side and on the game port, when <see cref="HttpsOptions.Enabled"/>. The first of these there is:
/// <list type="number">
/// <item>the one in the settings (<see cref="ServerOptions.CertificatePath"/>), read again when its file changes;</item>
/// <item>one from Let's Encrypt for the server's name or address (<see cref="CertificateRenewal"/>);</item>
/// <item>one that the server makes itself. It encrypts as well as the others, but nobody vouches for it: browsers warn, and the desktop client
/// has to be told its fingerprint.</item>
/// </list>
/// The last two have the same key, for good, and the fingerprint is the key's. So it stays the same when a certificate is renewed.
/// </summary>
public sealed class ServerCertificates
{
    private const string KeyFile = "key.pem";
    private const string TrustedFile = "trusted.pem";
    private static readonly TimeSpan OwnLifetime = TimeSpan.FromDays(800);
    private static readonly TimeSpan OwnRenewal = TimeSpan.FromDays(30);

    private readonly HttpsOptions _options;
    private readonly ServerOptions _server;
    private readonly TimeProvider _clock;
    private readonly ILogger<ServerCertificates> _log;
    private readonly Lock _lock = new();
    private ECDsa? _key;
    private X509Certificate2Collection? _trusted;
    private SslStreamCertificateContext? _trustedContext;
    private X509Certificate2? _own;
    private SslStreamCertificateContext? _ownContext;
    private DateTime _fileTime;
    private volatile SslStreamCertificateContext? _current;

    public ServerCertificates(IOptions<HttpsOptions> options, IOptions<ServerOptions> server, TimeProvider clock, ILogger<ServerCertificates> log)
    {
        _options = options.Value;
        _server = server.Value;
        _clock = clock;
        _log = log;
        Name = _options.Name;
    }

    public bool IsOn => _options.Enabled;

    /// <summary>The certificate is one from the settings: there is nothing to make or to order.</summary>
    public bool IsFromFile => _server.CertificatePath.Length > 0;

    /// <summary>What players connect to, a domain or an address; empty if that isn't known.</summary>
    public string Name { get; private set; }

    /// <summary>What a new connection is shown.</summary>
    public SslStreamCertificateContext Current
    {
        get
        {
            if (_current is { } current)
            {
                return current;
            }

            lock (_lock)
            {
                return _current ?? Choose();
            }
        }
    }

    /// <summary>The SHA-256 of the certificate's public key, in hex: what the desktop client is told to look for.</summary>
    public string Fingerprint => FingerprintOf(Current.TargetCertificate);

    /// <summary>For the status page.</summary>
    public string Status
    {
        get
        {
            if (!IsOn)
            {
                return "off";
            }

            var certificate = Current.TargetCertificate;
            var kind = IsFromFile ? "the certificate in the settings"
                : ReferenceEquals(_current, _trustedContext) ? $"a certificate from Let's Encrypt for {Name}"
                : "a certificate of its own making, which browsers warn of";

            return $"on port {_options.Port}, with {kind}, until {certificate.NotAfter.ToUniversalTime():yyyy-MM-dd HH:mm} UTC";
        }
    }

    internal static string FingerprintOf(X509Certificate2 certificate) => Convert.ToHexString(SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo()));

    /// <summary>
    /// Time has passed, and the server's name may have changed: takes the certificate that is right now. False if it can't be read, and the one there is
    /// goes on.
    /// </summary>
    /// <param name="name">What players connect to now.</param>
    public void Refresh(string name)
    {
        lock (_lock)
        {
            Name = name;
            Choose();
        }
    }

    /// <summary>The key that a certificate is ordered for.</summary>
    internal ECDsa Key
    {
        get
        {
            lock (_lock)
            {
                return _key ??= LoadKey(Path.Combine(_options.FolderPath, KeyFile));
            }
        }
    }

    /// <summary>When the trusted certificate is due for another: null if there is none for <see cref="Name"/>.</summary>
    internal DateTime? TrustedRenewal
    {
        get
        {
            lock (_lock)
            {
                if (_trusted is null || !IsFor(_trusted[0], Name))
                {
                    return null;
                }

                // Those that last for days need time for a few tries; those that last for months are renewed in their last third.
                var certificate = _trusted[0];
                var lifetime = certificate.NotAfter - certificate.NotBefore;

                return certificate.NotAfter.ToUniversalTime() - (lifetime < TimeSpan.FromDays(10) ? lifetime / 2 : lifetime / 3);
            }
        }
    }

    /// <summary>A certificate has come, with those that vouch for it.</summary>
    internal void UseTrusted(string chain)
    {
        lock (_lock)
        {
            var certificates = new X509Certificate2Collection();
            certificates.ImportFromPem(chain);

            if (certificates.Count == 0 || FingerprintOf(certificates[0]) != FingerprintOf(Key) || !IsFor(certificates[0], Name))
            {
                throw new CryptographicException("The certificate isn't the one that was ordered.");
            }

            WriteSecretly(Path.Combine(_options.FolderPath, TrustedFile), chain);
            TakeTrusted(certificates);
            Choose();
        }
    }

    /// <summary>The account's or the certificate's key: the one in the file, or a new one, which is kept there.</summary>
    internal static ECDsa LoadKey(string path)
    {
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        if (File.Exists(path))
        {
            key.ImportFromPem(File.ReadAllText(path));
        }
        else
        {
            WriteSecretly(path, key.ExportPkcs8PrivateKeyPem());
        }

        return key;
    }

    private static string FingerprintOf(ECDsa key) => Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));

    /// <summary>Under the lock.</summary>
    private SslStreamCertificateContext Choose()
    {
        if (IsFromFile)
        {
            return ReadFile();
        }

        if (_trusted is null && File.Exists(Path.Combine(_options.FolderPath, TrustedFile)))
        {
            try
            {
                var certificates = new X509Certificate2Collection();
                certificates.ImportFromPemFile(Path.Combine(_options.FolderPath, TrustedFile));

                if (certificates.Count > 0 && FingerprintOf(certificates[0]) == FingerprintOf(Key))
                {
                    TakeTrusted(certificates);
                }
            }
            catch (CryptographicException exception)
            {
                _log.LogWarning("The certificate in {Folder} can't be read: {Message}", _options.FolderPath, exception.Message);
            }
        }

        var now = _clock.GetUtcNow().UtcDateTime;

        if (_trusted is not null && _trusted[0].NotAfter.ToUniversalTime() > now && (Name.Length == 0 || IsFor(_trusted[0], Name)))
        {
            return Show(_trustedContext!);
        }

        if (_own is null || _own.NotAfter.ToUniversalTime() - now < OwnRenewal || (Name.Length > 0 && !IsFor(_own, Name)))
        {
            _own = MakeOwn(now);
            _ownContext = ContextOf(_own, []);
        }

        return Show(_ownContext!);
    }

    private SslStreamCertificateContext Show(SslStreamCertificateContext context)
    {
        if (!ReferenceEquals(_current, context))
        {
            _current = context;
            _log.LogInformation("HTTPS {Status}. Its fingerprint, for the desktop client: {Fingerprint}", Status, FingerprintOf(context.TargetCertificate));
        }

        return context;
    }

    private void TakeTrusted(X509Certificate2Collection certificates)
    {
        _trusted = certificates;
        using var withKey = certificates[0].CopyWithPrivateKey(Key);
        _trustedContext = ContextOf(withKey, [.. certificates.Skip(1)]);
    }

    /// <summary>The settings' certificate, if its file has changed. What can't be read now, such as half a file, is tried again.</summary>
    private SslStreamCertificateContext ReadFile()
    {
        var time = File.GetLastWriteTimeUtc(_server.CertificatePath);

        if (_current is { } current && time == _fileTime)
        {
            return current;
        }

        try
        {
            var certificate = GameServerService.LoadCertificate(_server)!;
            var others = new X509Certificate2Collection();

            if (Path.GetExtension(_server.CertificatePath).ToLowerInvariant() is not (".pfx" or ".p12"))
            {
                others.ImportFromPemFile(_server.CertificatePath);
            }

            _fileTime = time;

            return Show(SslStreamCertificateContext.Create(certificate, [.. others.Where(other => other.Thumbprint != certificate.Thumbprint)]));
        }
        catch (Exception exception) when (_current is not null && exception is CryptographicException or IOException or InvalidOperationException)
        {
            _log.LogWarning("The certificate {Path} can't be read again, and the one from before goes on: {Message}", _server.CertificatePath, exception.Message);

            return _current!;
        }
    }

    private X509Certificate2 MakeOwn(DateTime now)
    {
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);

        if (IPAddress.TryParse(Name, out var address))
        {
            names.AddIpAddress(address);
        }
        else if (Name.Length > 0)
        {
            names.AddDnsName(Name);
        }

        // For players on the same network.
        foreach (var local in NetworkInterface.GetAllNetworkInterfaces().Where(adapter => adapter.OperationalStatus == OperationalStatus.Up)
            .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses).Select(unicast => unicast.Address)
            .Where(local => local.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(local) && !local.Equals(address)).Distinct())
        {
            names.AddIpAddress(local);
        }

        var request = new CertificateRequest("CN=YPool server", Key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        return request.CreateSelfSigned(now.AddDays(-1), now + OwnLifetime);
    }

    /// <summary>Windows' TLS can't use a key that is only in memory, so it gets it as a file of its own would bring it.</summary>
    private static SslStreamCertificateContext ContextOf(X509Certificate2 certificate, X509Certificate2Collection others) =>
        SslStreamCertificateContext.Create(X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pkcs12), null), others, offline: true);

    private static bool IsFor(X509Certificate2 certificate, string name) => name.Length > 0 && certificate.MatchesHostname(name, allowCommonName: false);

    /// <summary>For this user's eyes only. (On Windows the application data are.) The file is there whole or not at all.</summary>
    private static void WriteSecretly(string path, string text)
    {
        var folder = Path.GetDirectoryName(path)!;
        var draft = $"{path}.new";

        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };

        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var writer = new StreamWriter(draft, options))
        {
            writer.Write(text);
        }

        File.Move(draft, path, overwrite: true);
    }
}
