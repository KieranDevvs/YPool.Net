using System;
using System.Net.Http;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Browser;
using Avalonia.Media;
using YPool.Client.Hosting;

[assembly: SupportedOSPlatform("browser")]

namespace YPool.Client.Browser;

/// <summary>The browser client: started by <c>main.js</c> with the page's address.</summary>
internal static class Program
{
    private static async Task Main(string[] args)
    {
        await JSHost.ImportAsync(BrowserInterop.Module, "../ypool.js");
        await JSHost.ImportAsync(BrowserInterop.Phone, "../phone.js");
        var page = new Uri(args.Length > 0 ? args[0] : BrowserInterop.PageAddress());

        BrowserApp.Parameters = WebClientParameters.Build(page, await ReadConfigurationAsync(page));

        await AppBuilder.Configure<BrowserApp>()
            .With(new FontManagerOptions { DefaultFamilyName = BrowserApp.FontFamilyName })
            .StartBrowserAppAsync("out");
    }

    /// <summary><c>ypool.json</c> next to the page (null when there's none).</summary>
    private static async Task<string?> ReadConfigurationAsync(Uri page)
    {
        try
        {
            using var http = new HttpClient();
            using var response = await http.GetAsync(new Uri(page, "ypool.json"));

            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : null;
        }
        catch (HttpRequestException exception)
        {
            Console.Error.WriteLine($"cannot read ypool.json: {exception.Message}");

            return null;
        }
    }
}
