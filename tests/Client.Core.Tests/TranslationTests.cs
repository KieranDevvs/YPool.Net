using System;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using YPool.Client.Core.Text;

namespace YPool.Client.Core.Tests;

/// <summary>What can be checked of the 49 translations without knowing the languages: that they are there, and fit where they are put.</summary>
public partial class TranslationTests
{
    public static TheoryData<string> Languages => [.. ClientStrings.AvailableLanguages.Where(language => language != "us")];

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryMessageIsTranslatedWithItsPlaces(string language)
    {
        var english = UiMessages.All("us");
        var translated = UiMessages.All(language);
        Assert.True(english.Count > 90);

        foreach (var (key, text) in english)
        {
            Assert.True(translated.TryGetValue(key, out var translation), $"{key} is missing");
            Assert.Equal(Places(text), Places(translation!));
            Assert.False(translation!.Contains('\\', StringComparison.Ordinal), $"{key}: {translation}");
            Assert.Equal(translation.Trim(), translation);
        }
    }

    /// <summary>Many of these are joined to a number or a name, so the spaces at their ends count.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryDictionaryTextFitsWhereTheEnglishDoes(string language)
    {
        var english = ClientStrings.Load();
        var translated = ClientStrings.Load(language);

        foreach (var id in Enum.GetValues<TextId>())
        {
            if (english.TryGet(id) is not { } text || translated.TryGet(id) is not { } translation)
            {
                continue;
            }

            Assert.Equal((id, Start(text), End(text)), (id, Start(translation), End(translation)));
            Assert.False(translation.Contains('\\', StringComparison.Ordinal), $"{id}: {translation}");
        }
    }

    private static string Places(string text) => string.Join(' ', Place().Matches(text).Select(match => match.Value).Order());

    private static string Start(string text) => text[..^text.TrimStart().Length];

    private static string End(string text) => text[text.TrimEnd().Length..];

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex Place();
}
