namespace YPool.Client.Toolkit;

/// <summary><c>y.utils.Formater</c> (sic): number formatting for pings and clocks.</summary>
public static class Formater
{
    /// <summary>value / digits with two decimals (e.g. 1234, 1000 → "1.23").</summary>
    public static string FormatFloat(int value, int digits)
    {
        var hundredths = (int)(value * 100L / digits % 100L);
        return $"{value / digits}.{(hundredths >= 10 ? "" : "0")}{hundredths}";
    }

    /// <summary>Zero-padded to <paramref name="digits"/> digits.</summary>
    public static string FormatInt(int value, int digits)
    {
        var divisor = 1;

        for (var place = 1; place < digits; place++)
        {
            divisor *= 10;
        }

        var builder = new System.Text.StringBuilder();

        for (; divisor > 0; divisor /= 10)
        {
            builder.Append((char)(48 + value / divisor));
            value %= divisor;
        }

        return builder.ToString();
    }

    /// <summary>m:ss.</summary>
    public static string FormatTimer(long milliseconds)
    {
        var totalSeconds = (int)milliseconds / 1000;
        var seconds = totalSeconds % 60;

        return $"{totalSeconds / 60}:{FormatInt(seconds, 2)}";
    }
}
