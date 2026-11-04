using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Text;

/// <summary>
/// The legacy client's localised strings (Java <c>YahooStringLookuper</c> over <c>yog/y/po/&lt;lang&gt;-ti.ldict</c>).
/// A dictionary file is a sequence of (int16 id, modified-UTF-8 string); ids are looked up by their low 16 bits,
/// and a missing id reads "X", as in Java. All 50 languages ship embedded in this assembly.
/// </summary>
public sealed class ClientStrings
{
    private readonly string?[] _strings = new string?[8192];

    public static IReadOnlyList<string> AvailableLanguages { get; } = typeof(ClientStrings).Assembly.GetManifestResourceNames()
        .Where(resourceName => resourceName.StartsWith("YPool.Client.Core.Text.", StringComparison.Ordinal) && resourceName.EndsWith("-ti.ldict", StringComparison.Ordinal))
        .Select(resourceName => resourceName["YPool.Client.Core.Text.".Length..^"-ti.ldict".Length])
        .Order(StringComparer.Ordinal)
        .ToList();

    /// <summary>Loads the embedded dictionary for <paramref name="internationalCode"/> (falls back to "us").</summary>
    public static ClientStrings Load(string internationalCode = "us")
    {
        var assembly = typeof(ClientStrings).Assembly;
        var stream = assembly.GetManifestResourceStream($"YPool.Client.Core.Text.{internationalCode}-ti.ldict")
            ?? assembly.GetManifestResourceStream("YPool.Client.Core.Text.us-ti.ldict");

        using (stream)
        {
            using var copy = new MemoryStream();
            stream!.CopyTo(copy);

            return Parse(copy.ToArray());
        }
    }

    public static ClientStrings Parse(ReadOnlyMemory<byte> data)
    {
        var result = new ClientStrings();
        var input = new WireReader(data);

        // Java: read (short, UTF) pairs until EOF; negative ids are skipped.
        while (input.Remaining >= 2)
        {
            var id = input.ReadShort();

            if (input.Remaining < 2)
            {
                break;
            }

            var text = input.ReadString();

            if (id >= 0 && id < result._strings.Length)
            {
                result._strings[id] = text;
            }
        }

        return result;
    }

    public int Count => _strings.Count(text => text is not null);

    /// <summary>Java <c>lookupString</c>: "X" when missing.</summary>
    public string this[int id] => TryGet(id) ?? "X";

    public string? TryGet(int id) => (id & 0xffff) < _strings.Length ? _strings[id & 0xffff] : null;
}
