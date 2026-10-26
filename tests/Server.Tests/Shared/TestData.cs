using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace YPool.Server.Tests;

/// <summary>Locates the shared baseline files (dotnet/baselines) from the test output directory.</summary>
internal static class TestData
{
    public static string BaselinesDirectory { get; } = Find();

    private static string Find()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "baselines");

            if (File.Exists(Path.Combine(candidate, "README.md")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException($"could not find dotnet/baselines above {AppContext.BaseDirectory}");
    }

    public static string PathOf(params string[] parts) => Path.Combine([BaselinesDirectory, .. parts]);

    public static IEnumerable<string> ReadLines(string path)
    {
        using Stream raw = File.OpenRead(path);
        using var stream = path.EndsWith(".gz", StringComparison.Ordinal) ? new GZipStream(raw, CompressionMode.Decompress) : raw;
        using var reader = new StreamReader(stream);

        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    public static int Hex32(string text) => unchecked((int)Convert.ToUInt32(text, 16));

    public static long Hex64(string text) => unchecked((long)Convert.ToUInt64(text, 16));
}
