using System;
using System.Net.WebSockets;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using YPool.Common.Protocol;
using YPool.Server.Net;

namespace YPool.Server.Http;

/// <summary>
/// <c>/game</c>: the game protocol over a WebSocket, for the browser client (browsers can't open TCP
/// connections). The bytes are exactly those of the TCP port, sent as binary messages.
/// </summary>
public static class GameSocketEndpoint
{
    public static IEndpointRouteBuilder MapGameSocket(this IEndpointRouteBuilder endpoints)
    {
        endpoints.Map($"/{GameRoutes.Socket}", RunAsync);

        return endpoints;
    }

    private static async Task<IResult> RunAsync(HttpContext http, GameServerService game, IOptions<WebClientOptions> options)
    {
        if (!http.WebSockets.IsWebSocketRequest)
        {
            return Results.Text("The game protocol, over a WebSocket.", statusCode: StatusCodes.Status400BadRequest);
        }

        // Browsers send the page's origin; only allowed pages may connect (other clients send none).
        if (http.Request.Headers.Origin is [{ } origin] && !IsSameOrigin(http, origin) && !options.Value.AllowsOrigin(origin))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        using var place = game.Enter(http.Connection.RemoteIpAddress);

        if (place is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        using var socket = await http.WebSockets.AcceptWebSocketAsync();
        await using var stream = WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: false);
        var remote = http.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

        await game.RunConnectionAsync(new StreamTransport(stream), socket.Abort, remote, http.RequestAborted);

        if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, http.RequestAborted);
            }
            catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
            {
                // The browser went first.
            }
        }

        return Results.Empty;
    }

    /// <summary>The page was served by this server (the hosted client).</summary>
    internal static bool IsSameOrigin(HttpContext http, string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && string.Equals(uri.Authority, http.Request.Host.Value, StringComparison.OrdinalIgnoreCase);
}
