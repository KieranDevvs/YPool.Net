using System;

namespace YPool.Server.Upnp;

/// <summary>The gateway refused a request: its UPnP error code (e.g. 718, the port is mapped to another client).</summary>
public sealed class UpnpException(int errorCode, string description)
    : Exception($"UPnP error {errorCode}: {description}")
{
    /// <summary><c>ConflictInMappingEntry</c>: another client has this port.</summary>
    public const int ConflictInMappingEntry = 718;

    /// <summary><c>OnlyPermanentLeasesSupported</c>: the gateway only takes mappings without an expiry.</summary>
    public const int OnlyPermanentLeasesSupported = 725;

    /// <summary><c>NoSuchEntryInArray</c>: there's no such mapping.</summary>
    public const int NoSuchEntryInArray = 714;

    public int ErrorCode { get; } = errorCode;

    public string Description { get; } = description;
}
