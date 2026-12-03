using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace YPool.Server.Tests;

/// <summary>A self-signed certificate for localhost, written to a temporary folder as PKCS#12 and as PEM.</summary>
internal sealed class TestCertificate : IDisposable
{
    public const string Password = "test-password";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ypool-cert-{Guid.NewGuid():N}");

    public TestCertificate()
    {
        Directory.CreateDirectory(_folder);
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        Thumbprint = certificate.Thumbprint;

        PfxPath = Path.Combine(_folder, "game.pfx");
        File.WriteAllBytes(PfxPath, certificate.Export(X509ContentType.Pfx, Password));
        PemPath = Path.Combine(_folder, "game.pem");
        File.WriteAllText(PemPath, certificate.ExportCertificatePem());
        KeyPath = Path.Combine(_folder, "game.key");
        File.WriteAllText(KeyPath, key.ExportPkcs8PrivateKeyPem());
        EncryptedKeyPath = Path.Combine(_folder, "game-encrypted.key");
        File.WriteAllText(EncryptedKeyPath, key.ExportEncryptedPkcs8PrivateKeyPem(Password,
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 100_000)));
    }

    public string Thumbprint { get; }

    public string PfxPath { get; }

    public string PemPath { get; }

    public string KeyPath { get; }

    public string EncryptedKeyPath { get; }

    /// <summary>Accepts this certificate (and nothing else), as a client that pinned it would.</summary>
    public bool Accepts(object sender, X509Certificate? certificate, X509Chain? chain, System.Net.Security.SslPolicyErrors errors) =>
        certificate is not null && string.Equals(certificate.GetCertHashString(), Thumbprint, StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
