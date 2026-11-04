using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace YPool.Client.Tests;

/// <summary>
/// The account endpoints, faked at the HTTP layer: records each form post and answers with <see cref="Reply"/>
/// (the legacy plain-text body, e.g. <c>OK</c> / <c>cookie=…</c> / <c>ycookie=…</c>).
/// </summary>
internal sealed class FakeAccountServer : HttpMessageHandler
{
    public List<(string Url, Dictionary<string, string> Form)> Requests { get; } = [];

    /// <summary>The body for a request to the given URL (may throw, or not complete yet).</summary>
    public Func<string, Task<string>> Reply { get; set; } = _ => Task.FromResult("ERROR");

    public HttpClient CreateClient() => new(this);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        var form = body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => Decode(pair[0]), pair => pair.Length > 1 ? Decode(pair[1]) : "");
        var url = request.RequestUri!.AbsoluteUri;
        Requests.Add((url, form));

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(await Reply(url)) };
    }

    private static string Decode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));
}
