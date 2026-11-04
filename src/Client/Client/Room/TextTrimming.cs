namespace YPool.Client.Room;

/// <summary>Java <c>String</c> behaviour that differs from .NET's.</summary>
internal static class TextTrimming
{
    /// <summary>Java <c>String.trim</c>: strips characters up to U+0020 from both ends (not Unicode white space).</summary>
    public static string Trim(string text)
    {
        int start = 0, end = text.Length;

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
