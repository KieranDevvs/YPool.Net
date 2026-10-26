using System.Collections.Generic;

namespace YPool.Server.Upnp;

/// <summary>What a search for the router found.</summary>
/// <param name="Gateway">The router's port forwarding service (null: none found).</param>
/// <param name="SearchedFrom">The interfaces the search went out of.</param>
/// <param name="Answered">The devices that answered without a port forwarding service.</param>
public sealed record UpnpDiscoveryResult(UpnpGateway? Gateway, IReadOnlyList<string> SearchedFrom, IReadOnlyList<string> Answered);
