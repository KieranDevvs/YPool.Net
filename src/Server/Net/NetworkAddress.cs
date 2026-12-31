using System;
using System.Net;
using System.Net.Sockets;

namespace YPool.Server.Net;

/// <summary>Whose address it is that a connection comes from.</summary>
internal static class NetworkAddress
{
    /// <summary>What counts as one address, or null for this computer. With IPv6 a home has a whole network (64 bits) to itself.</summary>
    public static IPAddress? KeyOf(IPAddress address)
    {
        address = Plain(address);

        if (IPAddress.IsLoopback(address))
        {
            return null;
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address;
        }

        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();

        return new IPAddress(bytes);
    }

    /// <summary>It is somewhere on the internet: neither this computer nor one on the same private network.</summary>
    public static bool IsPublic(IPAddress address)
    {
        address = Plain(address);

        if (IPAddress.IsLoopback(address))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return !address.IsIPv6LinkLocal && !address.IsIPv6UniqueLocal && !address.IsIPv6SiteLocal;
        }

        return address.GetAddressBytes() is not ([10, ..] or [172, >= 16 and <= 31, ..] or [192, 168, ..] or [169, 254, ..] or [100, >= 64 and <= 127, ..]);
    }

    private static IPAddress Plain(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
