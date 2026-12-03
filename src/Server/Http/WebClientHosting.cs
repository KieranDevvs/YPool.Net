using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace YPool.Server.Http;

/// <summary>
/// Serves the published browser client (<see cref="WebClientOptions"/>): its static files at <c>/play/</c>. Files
/// are sent precompressed (the publish writes <c>.br</c> and <c>.gz</c> copies) when the browser accepts it.
/// </summary>
public static class WebClientHosting
{
    /// <summary>The precompressed copies served, best first: (Accept-Encoding name, file extension).</summary>
    private static readonly (string Name, string Extension)[] PrecompressedEncodings = [("br", ".br"), ("gzip", ".gz")];

    /// <summary>
    /// Adds the client's files to the pipeline when they're there. Returns where it's served (<c>/play</c>; ""
    /// for the site's root), or null when it isn't.
    /// </summary>
    public static string? UseWebClient(this WebApplication application)
    {
        var options = application.Services.GetRequiredService<IOptions<WebClientOptions>>().Value;
        var log = application.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(WebClientHosting));

        if (!options.Enabled)
        {
            return null;
        }

        var folder = Path.GetFullPath(options.Folder, AppContext.BaseDirectory);

        if (!File.Exists(Path.Combine(folder, "index.html")))
        {
            log.LogInformation("No web client in {Folder} (it was built with -p:WebClient=false, or the folder was moved)", folder);

            return null;
        }

        var basePath = options.Path.Trim('/') is { Length: > 0 } trimmed ? $"/{trimmed}" : "";
        var files = new PhysicalFileProvider(folder);
        var types = ContentTypes();

        // "/play" → "/play/": the page loads its files relative to itself.
        if (basePath.Length > 0)
        {
            application.Use(async (http, next) =>
            {
                if (http.Request.Path.Equals(basePath, StringComparison.OrdinalIgnoreCase))
                {
                    http.Response.Redirect($"{basePath}/{http.Request.QueryString}");

                    return;
                }

                await next();
            });
        }

        application.Use(async (http, next) =>
        {
            if (!HttpMethods.IsGet(http.Request.Method) && !HttpMethods.IsHead(http.Request.Method)
                || !http.Request.Path.StartsWithSegments(basePath, StringComparison.OrdinalIgnoreCase, out var rest)
                || !await TrySendAsync(http, files, types, rest.Value is null or "/" or "" ? "/index.html" : rest.Value))
            {
                await next();
            }
        });

        log.LogInformation("Web client at {Path}/ (from {Folder})", basePath, folder);

        return basePath;
    }

    private static FileExtensionContentTypeProvider ContentTypes()
    {
        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".wasm"] = "application/wasm";
        types.Mappings[".dat"] = "application/octet-stream";
        types.Mappings[".blat"] = "application/octet-stream";
        types.Mappings[".pdb"] = "application/octet-stream";
        types.Mappings[".json"] = "application/json";
        types.Mappings[".js"] = "text/javascript";
        types.Mappings[".mjs"] = "text/javascript";

        return types;
    }

    /// <summary>Sends the file at <paramref name="path"/> (compressed if a copy is there and accepted); false if there's no such file.</summary>
    private static async Task<bool> TrySendAsync(HttpContext http, PhysicalFileProvider files, FileExtensionContentTypeProvider types, string path)
    {
        var file = files.GetFileInfo(path);

        if (!file.Exists || file.IsDirectory || !types.TryGetContentType(path, out var contentType))
        {
            return false;
        }

        var accepted = http.Request.Headers.AcceptEncoding.ToString();
        string? encoding = null;

        foreach (var (name, extension) in PrecompressedEncodings)
        {
            if (accepted.Contains(name, StringComparison.OrdinalIgnoreCase) && files.GetFileInfo($"{path}{extension}") is { Exists: true } compressed)
            {
                file = compressed;
                encoding = name;

                break;
            }
        }

        var response = http.Response;
        var tag = $"\"{file.Length.ToString("x", CultureInfo.InvariantCulture)}-{file.LastModified.UtcTicks.ToString("x", CultureInfo.InvariantCulture)}{encoding}\"";
        response.Headers.ETag = tag;
        response.Headers.CacheControl = "no-cache";
        response.Headers.Vary = "Accept-Encoding";

        if (http.Request.Headers.IfNoneMatch == tag)
        {
            response.StatusCode = StatusCodes.Status304NotModified;

            return true;
        }

        response.ContentType = contentType;
        response.ContentLength = file.Length;

        if (encoding is not null)
        {
            response.Headers.ContentEncoding = encoding;
        }

        if (HttpMethods.IsGet(http.Request.Method))
        {
            await response.SendFileAsync(file, http.RequestAborted);
        }

        return true;
    }
}
