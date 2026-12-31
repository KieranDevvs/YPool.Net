using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace YPool.Client.Core.Text;

/// <summary>
/// The newer interface texts that aren't in the <c>.ldict</c> dictionaries (login dialog and the like),
/// read from the bundled <c>ui_messages.tsv</c> (locale, key, value; <c>\n</c> starts a new line).
/// Lookup falls back to English, then to the caller's default.
/// </summary>
public sealed class UiMessages
{
    private static readonly ConcurrentDictionary<string, Dictionary<string, string>> ByLocale = new(StringComparer.Ordinal);
    private static string[]? _lines;

    private readonly string _locale;

    public UiMessages(string? internationalCode) => _locale = Normalize(internationalCode);

    public static string Normalize(string? locale) =>
        string.IsNullOrWhiteSpace(locale) ? "us" : locale.Trim().ToLowerInvariant().Replace('-', '_');

    /// <summary>All the texts there are in a language.</summary>
    public static IReadOnlyDictionary<string, string> All(string locale) => Load(Normalize(locale));

    public string Get(string key, string fallback)
    {
        Load(_locale).TryGetValue(key, out var value);

        if (string.IsNullOrEmpty(value) && !string.Equals(_locale, "us", StringComparison.OrdinalIgnoreCase))
        {
            Load("us").TryGetValue(key, out value);
        }

        return string.IsNullOrEmpty(value) ? fallback : value;
    }

    /// <summary>
    /// With <paramref name="arguments"/> for <c>{0}</c>, <c>{1}</c> and so on. What looks like one of those in an argument, such as a
    /// player's words, stays as it is.
    /// </summary>
    public string Get(string key, string fallback, params ReadOnlySpan<string> arguments)
    {
        var text = Get(key, fallback);
        var result = new StringBuilder(text.Length);

        for (var at = 0; at < text.Length; at++)
        {
            if (text[at] == '{' && at + 2 < text.Length && text[at + 2] == '}' && text[at + 1] - '0' is >= 0 and var number && number < arguments.Length)
            {
                result.Append(arguments[number]);
                at += 2;
            }
            else
            {
                result.Append(text[at]);
            }
        }

        return result.ToString();
    }

    private static Dictionary<string, string> Load(string locale) => ByLocale.GetOrAdd(locale, localeName =>
    {
        var messages = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var line in Lines())
        {
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var first = line.IndexOf('\t');

            if (first < 0)
            {
                continue;
            }

            var second = line.IndexOf('\t', first + 1);

            if (second < 0)
            {
                continue;
            }

            if (!string.Equals(localeName, line[..first].Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            messages[line[(first + 1)..second].Trim()] = line[(second + 1)..].Replace("\\n", "\n", StringComparison.Ordinal);
        }

        return messages;
    });

    private static string[] Lines()
    {
        if (_lines is not null)
        {
            return _lines;
        }

        using var stream = typeof(UiMessages).Assembly.GetManifestResourceStream("YPool.Client.Core.Text.ui_messages.tsv");

        if (stream is null)
        {
            return _lines = [];
        }

        // The original's reader kept a leading byte-order mark, so the header line never matched a locale either.
        using var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false);
        var list = new List<string>();

        while (reader.ReadLine() is { } line)
        {
            list.Add(line);
        }

        return _lines = [.. list];
    }
}
