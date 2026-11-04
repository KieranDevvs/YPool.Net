using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using YPool.Client.Drawing;

namespace YPool.Client.Hosting;

/// <summary>What the desktop and browser hosts do the same way: images, the shot files and the screen size status.</summary>
public static class HostServices
{
    /// <summary>The shot recorder's exports (JSON).</summary>
    public static readonly FilePickerFileType ShotFiles = new("YPool shots") { Patterns = ["*.json"], MimeTypes = ["application/json"] };

    /// <summary>
    /// Java <c>getImage</c>: downloads an HTTP(S) image with <paramref name="http"/>. <paramref name="loaded"/> runs
    /// where the await resumes (the UI thread); failures are written to stderr.
    /// </summary>
    public static async void LoadImage(HttpClient http, string url, Action<PixelImage> loaded)
    {
        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return;
            }

            var data = await http.GetByteArrayAsync(uri);

            if (PixelImage.Decode(data) is { } image)
            {
                loaded(image);
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"cannot load {url}: {exception.Message}");
        }
    }

    /// <summary>The shot recorder's Open: a file picker over <paramref name="owner"/>, then the file's contents (null: cancelled).</summary>
    public static async Task<byte[]?> OpenShotFileAsync(Visual? owner)
    {
        if (owner is null || TopLevel.GetTopLevel(owner)?.StorageProvider is not { CanOpen: true } storage)
        {
            return null;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open shots",
            AllowMultiple = false,
            FileTypeFilter = [ShotFiles, FilePickerFileTypes.All],
        });

        if (files.Count == 0)
        {
            return null;
        }

        await using var stream = await files[0].OpenReadAsync();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);

        return memory.ToArray();
    }

    /// <summary>The screen size as Java's <c>Dimension.toString()</c> wrote it (the applet reports it to the server).</summary>
    public static string ScreenSizeStatus(int width, int height) => $"java.awt.Dimension[width={width},height={height}]";
}
