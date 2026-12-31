using System;

namespace YPool.Server.Https;

/// <summary>A certificate can't be had, and why.</summary>
public sealed class AcmeException(string message, string type = "") : Exception(message)
{
    /// <summary>The kind of trouble (<c>urn:ietf:params:acme:error:…</c>), or empty.</summary>
    public string Type { get; } = type;
}
