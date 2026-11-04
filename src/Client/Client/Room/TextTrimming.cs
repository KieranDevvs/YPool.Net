namespace YPool.Client.Room;

/// <summary>The original's string trimming, which differs from .NET's.</summary>
internal static class TextTrimming
{
    /// <summary>Strips characters up to U+0020 from both ends (not Unicode white space).</summary>
    public static string Trim(string text)
    {
        var start = 0;
        var end = text.Length;

        while (start < end && text[start] <= ' ')
        {
            start++;
        }

        while (end > start && text[end - 1] <= ' ')
        {
            end--;
        }

        return text[start..end];
    }
}
