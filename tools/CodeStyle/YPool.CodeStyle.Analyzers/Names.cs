using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YPool.CodeStyle;

/// <summary>
/// YP0006: names made of full words. The words that aren't (with the full word to use) and the short words that
/// are allowed come from <c>tools/CodeStyle/abbreviations.txt</c>.
/// </summary>
public sealed class Names
{
    public const string FileName = "abbreviations.txt";

    private static readonly Regex Coordinate = new("^[xyzXYZ][0-9]?$", RegexOptions.CultureInvariant);
    private static readonly Regex Numbered = new("^[A-Za-z]{1,2}[0-9]+$", RegexOptions.CultureInvariant);
    private static readonly Regex Words = new("[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+", RegexOptions.CultureInvariant);

    private readonly Dictionary<string, string> _abbreviations = new(StringComparer.Ordinal);
    private readonly HashSet<string> _allowed = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the list: one entry per line, <c>abbreviation replacement</c> (e.g. <c>btn button</c>) or
    /// <c>allow word</c>; <c>#</c> starts a comment.
    /// </summary>
    public Names(string? text)
    {
        foreach (var rawLine in (text ?? "").Split('\n'))
        {
            var line = rawLine.Split('#')[0].Trim();

            if (line.Length == 0)
            {
                continue;
            }

            var fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (fields.Length == 2 && fields[0] == "allow")
            {
                _allowed.Add(fields[1].ToLowerInvariant());
            }
            else if (fields.Length == 2)
            {
                _abbreviations[fields[0].ToLowerInvariant()] = fields[1];
            }
        }
    }

    /// <summary>The kinds of name the rule checks.</summary>
    public enum Kind
    {
        Local,
        ForLoopCounter,
        Parameter,
        Field,
        Property,
        Method,
        Event,
    }

    /// <summary>
    /// Why <paramref name="name"/> is not made of full words (null when it is), and a better name when the list
    /// gives one.
    /// </summary>
    public string? Problem(string name, Kind kind, out string? suggestion)
    {
        suggestion = null;
        var bare = name.TrimStart('_', '@');

        if (bare.Length == 0 || Coordinate.IsMatch(bare) || _allowed.Contains(bare.ToLowerInvariant()))
        {
            return null;
        }

        if (kind == Kind.ForLoopCounter && bare is "i" or "j" or "k")
        {
            return null;
        }

        if (Numbered.IsMatch(bare))
        {
            return "a letter and a number";
        }

        var matches = Words.Matches(bare).Cast<Match>().ToList();
        var parts = matches.Select(match => match.Value).ToList();
        var prefixLength = name.Length - bare.Length;
        var replaced = new StringBuilder(name.Length + 8);
        var copied = 0;
        var abbreviated = new List<string>();

        foreach (var match in matches)
        {
            var lower = match.Value.ToLowerInvariant();

            if (!_abbreviations.TryGetValue(lower, out var full) || _allowed.Contains(lower))
            {
                continue;
            }

            abbreviated.Add(match.Value);
            replaced.Append(name, copied, prefixLength + match.Index - copied);
            replaced.Append(char.IsUpper(match.Value[0]) ? $"{char.ToUpperInvariant(full[0])}{full.Substring(1)}" : full);
            copied = prefixLength + match.Index + match.Length;
        }

        replaced.Append(name, copied, name.Length - copied);

        if (abbreviated.Count > 0)
        {
            suggestion = replaced.ToString();
            return $"'{string.Join("', '", abbreviated)}' is short for a word";
        }

        if (bare.Length <= 2 && parts.Count == 1)
        {
            return bare.Length == 1 ? "a single letter" : "too short to be a word";
        }

        return null;
    }
}
