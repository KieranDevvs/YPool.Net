using System;
using System.Linq;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace YPool.Client.Core.Transport;

/// <summary>
/// Trusts a server whose certificate nobody vouches for, by its fingerprint: the SHA-256 of its public key, which the server writes in its log. Whoever has
/// that from the server's owner can be as sure of it as with a certificate that is trusted anyway.
/// </summary>
public static class CertificatePin
{
    /// <summary>
    /// Instead of a fingerprint: any certificate will do. Nobody can listen in on the way, but the player can't tell whether it is the right server, so
    /// somebody in between could pass for it.
    /// </summary>
    public const string Any = "any";

    /// <summary>A certificate is right if it is trusted anyway, or has this fingerprint.</summary>
    /// <param name="fingerprint">64 hex digits, whatever stands between them, or <see cref="Any"/>.</param>
    public static RemoteCertificateValidationCallback Accept(string fingerprint)
    {
        if (string.Equals(fingerprint, Any, StringComparison.OrdinalIgnoreCase))
        {
            return (_, certificate, _, _) => certificate is not null;
        }

        var wanted = new string([.. fingerprint.Where(char.IsAsciiLetterOrDigit)]);

        if (wanted.Length != 64 || !wanted.All(char.IsAsciiHexDigit))
        {
            throw new FormatException("A certificate's fingerprint has 64 hex digits.");
        }

        return (_, certificate, _, errors) => errors == SslPolicyErrors.None
            || (certificate is X509Certificate2 shown && string.Equals(FingerprintOf(shown), wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The SHA-256 of the certificate's public key, in hex.</summary>
    /// <param name="certificate">What a server showed.</param>
    internal static string FingerprintOf(X509Certificate2 certificate) =>
        Convert.ToHexString(SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo()));
}
