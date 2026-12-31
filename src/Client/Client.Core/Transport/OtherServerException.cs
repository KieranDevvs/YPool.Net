using System.Net.Http;

namespace YPool.Client.Core.Transport;

/// <summary>The server at an address has another key than the one that was there before (<see cref="KnownServers"/>).</summary>
public sealed class OtherServerException() : HttpRequestException(HttpRequestError.SecureConnectionError, "This isn't the server from last time");
