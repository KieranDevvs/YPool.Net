using System;
using System.Collections.Generic;
using System.Text.Json;
using YPool.Common.Protocol;

namespace YPool.Client.Hosting;

/// <summary>
/// The browser client's applet parameters: the defaults, then the page's <c>ypool.json</c>, then its query string
/// (<c>?room=advanced_lounge&amp;intl_code=de</c>). The game server is <c>server</c>: the address of its web side
/// (<c>https://games.example.com/</c>), by default the site the page came from. The account endpoints and the
/// game socket are found under it.
/// </summary>
public static class WebClientParameters
{
    /// <summary>The parameter holding the game socket's address (<c>ws://…/game</c>).</summary>
    public const string GameSocket = "game_socket";

    /// <param name="page">The page's address.</param>
    /// <param name="configuration">
    /// The contents of <c>ypool.json</c> (null: none): <c>{ "server": "https://games.example.com/", "parameters": { "room": "…" } }</c>.
    /// </param>
    public static Dictionary<string, string> Build(Uri page, string? configuration)
    {
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["room"] = "beginner_lounge",
            ["yport"] = "beginner_lounge",
            ["label"] = "Beginner Lounge",
            ["page_title"] = "YPool.Net",
            ["intl_code"] = "us",
        };
        string? server = null;

        if (!string.IsNullOrWhiteSpace(configuration))
        {
            using var document = JsonDocument.Parse(configuration, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });

            if (document.RootElement.TryGetProperty("server", out var serverElement) && serverElement.ValueKind == JsonValueKind.String)
            {
                server = serverElement.GetString();
            }

            if (document.RootElement.TryGetProperty("parameters", out var values) && values.ValueKind == JsonValueKind.Object)
            {
                foreach (var value in values.EnumerateObject())
                {
                    parameters[value.Name] = value.Value.ValueKind == JsonValueKind.String ? value.Value.GetString()! : value.Value.GetRawText();
                }
            }
        }

        foreach (var (key, value) in Query(page.Query))
        {
            if (key.Equals("server", StringComparison.OrdinalIgnoreCase))
            {
                server = value;
            }
            else
            {
                parameters[key] = value;
            }
        }

        // The server's web side: given, or the site the page is on (relative addresses are from the page).
        var serverAddress = string.IsNullOrWhiteSpace(server) ? new Uri(page, "/") : new Uri(page, server);

        if (!serverAddress.AbsolutePath.EndsWith('/'))
        {
            serverAddress = new Uri($"{serverAddress.GetLeftPart(UriPartial.Path)}/");
        }

        parameters["web_base"] = serverAddress.AbsoluteUri;
        var socketScheme = serverAddress.Scheme == Uri.UriSchemeHttps ? "wss" : "ws";
        parameters[GameSocket] = new UriBuilder(new Uri(serverAddress, GameRoutes.Socket)) { Scheme = socketScheme }.Uri.AbsoluteUri;

        return parameters;
    }

    private static IEnumerable<(string Key, string Value)> Query(string query)
    {
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equalsIndex = part.IndexOf('=');
            var key = Uri.UnescapeDataString((equalsIndex < 0 ? part : part[..equalsIndex]).Replace('+', ' '));
            var value = equalsIndex < 0 ? "" : Uri.UnescapeDataString(part[(equalsIndex + 1)..].Replace('+', ' '));

            if (key.Length > 0)
            {
                yield return (key, value);
            }
        }
    }
}
