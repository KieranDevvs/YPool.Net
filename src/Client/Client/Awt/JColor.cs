using System;
using SkiaSharp;

namespace YPool.Client.Awt;

/// <summary><c>java.awt.Color</c>: an immutable sRGB colour with Java's constants and arithmetic.</summary>
public sealed class JColor : IEquatable<JColor>
{
    private const double Factor = 0.7;

    public static readonly JColor White = new(255, 255, 255);
    public static readonly JColor LightGray = new(192, 192, 192);
    public static readonly JColor Gray = new(128, 128, 128);
    public static readonly JColor DarkGray = new(64, 64, 64);
    public static readonly JColor Black = new(0, 0, 0);
    public static readonly JColor Red = new(255, 0, 0);
    public static readonly JColor Pink = new(255, 175, 175);
    public static readonly JColor Orange = new(255, 200, 0);
    public static readonly JColor Yellow = new(255, 255, 0);
    public static readonly JColor Green = new(0, 255, 0);
    public static readonly JColor Magenta = new(255, 0, 255);
    public static readonly JColor Cyan = new(0, 255, 255);
    public static readonly JColor Blue = new(0, 0, 255);

    /// <summary>ARGB, as <c>getRGB()</c>.</summary>
    public int Value { get; }

    /// <summary><c>new Color(int rgb)</c>: opaque, the top byte is ignored.</summary>
    public JColor(int rgb) => Value = unchecked((int)0xff000000) | rgb;

    /// <summary><c>new Color(int argb, boolean hasAlpha)</c>.</summary>
    public JColor(int argb, bool hasAlpha) => Value = hasAlpha ? argb : unchecked((int)0xff000000) | argb;

    public JColor(int red, int green, int blue, int alpha = 255)
    {
        Check(red);
        Check(green);
        Check(blue);
        Check(alpha);
        Value = (alpha & 0xff) << 24 | (red & 0xff) << 16 | (green & 0xff) << 8 | blue & 0xff;
    }

    /// <summary><c>new Color(float r, float g, float b)</c>.</summary>
    public JColor(float red, float green, float blue)
        : this((int)(red * 255 + 0.5), (int)(green * 255 + 0.5), (int)(blue * 255 + 0.5))
    {
    }

    private static void Check(int component)
    {
        if (component is < 0 or > 255)
        {
            throw new ArgumentException("Color parameter outside of expected range");
        }
    }

    public int RedChannel => Value >> 16 & 0xff;

    public int GreenChannel => Value >> 8 & 0xff;

    public int BlueChannel => Value & 0xff;

    public int AlphaChannel => Value >> 24 & 0xff;

    /// <summary><c>getRGB()</c>.</summary>
    public int Rgb => Value;

    public SKColor ToSkia() => new((uint)Value);

    // Colours are immutable, so their brighter and darker shades (used by every 3D rectangle) are kept.
    private JColor? _brighter;
    private JColor? _darker;

    /// <summary><c>Color.brighter()</c>.</summary>
    public JColor Brighter() => _brighter ??= ComputeBrighter();

    private JColor ComputeBrighter()
    {
        int red = RedChannel, green = GreenChannel, blue = BlueChannel, alpha = AlphaChannel;
        var minimum = (int)(1.0 / (1.0 - Factor));

        if (red == 0 && green == 0 && blue == 0)
        {
            return new JColor(minimum, minimum, minimum, alpha);
        }

        if (red > 0 && red < minimum)
        {
            red = minimum;
        }

        if (green > 0 && green < minimum)
        {
            green = minimum;
        }

        if (blue > 0 && blue < minimum)
        {
            blue = minimum;
        }

        return new JColor(Math.Min((int)(red / Factor), 255), Math.Min((int)(green / Factor), 255), Math.Min((int)(blue / Factor), 255), alpha);
    }

    /// <summary><c>Color.darker()</c>.</summary>
    public JColor Darker() => _darker ??= new JColor(Math.Max((int)(RedChannel * Factor), 0), Math.Max((int)(GreenChannel * Factor), 0), Math.Max((int)(BlueChannel * Factor), 0), AlphaChannel);

    /// <summary>
    /// <paramref name="from"/> mixed with <paramref name="to"/>: <paramref name="amount"/> 0 is
    /// <paramref name="from"/>, 1 is <paramref name="to"/> (clamped). Opaque; channels truncated.
    /// </summary>
    public static JColor Blend(JColor from, JColor to, float amount)
    {
        amount = Math.Clamp(amount, 0.0F, 1.0F);
        var red = (int)(from.RedChannel * (1.0F - amount) + to.RedChannel * amount);
        var green = (int)(from.GreenChannel * (1.0F - amount) + to.GreenChannel * amount);
        var blue = (int)(from.BlueChannel * (1.0F - amount) + to.BlueChannel * amount);

        return new JColor(red, green, blue);
    }

    /// <summary><c>Color.HSBtoRGB</c>.</summary>
    public static int HsbToRgb(float hue, float saturation, float brightness)
    {
        int red = 0, green = 0, blue = 0;

        if (saturation == 0)
        {
            red = green = blue = (int)(brightness * 255.0f + 0.5f);
        }
        else
        {
            var sector = (hue - (float)Math.Floor(hue)) * 6.0f;
            var fraction = sector - (float)Math.Floor(sector);
            var minimumLevel = brightness * (1.0f - saturation);
            var fallingLevel = brightness * (1.0f - saturation * fraction);
            var risingLevel = brightness * (1.0f - saturation * (1.0f - fraction));

            switch ((int)sector)
            {
                case 0: red = (int)(brightness * 255.0f + 0.5f); green = (int)(risingLevel * 255.0f + 0.5f); blue = (int)(minimumLevel * 255.0f + 0.5f); break;
                case 1: red = (int)(fallingLevel * 255.0f + 0.5f); green = (int)(brightness * 255.0f + 0.5f); blue = (int)(minimumLevel * 255.0f + 0.5f); break;
                case 2: red = (int)(minimumLevel * 255.0f + 0.5f); green = (int)(brightness * 255.0f + 0.5f); blue = (int)(risingLevel * 255.0f + 0.5f); break;
                case 3: red = (int)(minimumLevel * 255.0f + 0.5f); green = (int)(fallingLevel * 255.0f + 0.5f); blue = (int)(brightness * 255.0f + 0.5f); break;
                case 4: red = (int)(risingLevel * 255.0f + 0.5f); green = (int)(minimumLevel * 255.0f + 0.5f); blue = (int)(brightness * 255.0f + 0.5f); break;
                case 5: red = (int)(brightness * 255.0f + 0.5f); green = (int)(minimumLevel * 255.0f + 0.5f); blue = (int)(fallingLevel * 255.0f + 0.5f); break;
            }
        }

        return unchecked((int)0xff000000) | red << 16 | green << 8 | blue;
    }

    /// <summary><c>Color.RGBtoHSB</c>.</summary>
    public static float[] RgbToHsb(int red, int green, int blue, float[]? hsbvals = null)
    {
        hsbvals ??= new float[3];
        var cmax = Math.Max(Math.Max(red, green), blue);
        var cmin = Math.Min(Math.Min(red, green), blue);
        var brightness = cmax / 255.0f;
        var saturation = cmax != 0 ? (cmax - cmin) / (float)cmax : 0;
        float hue;

        if (saturation == 0)
        {
            hue = 0;
        }
        else
        {
            var redc = (cmax - red) / (float)(cmax - cmin);
            var greenc = (cmax - green) / (float)(cmax - cmin);
            var bluec = (cmax - blue) / (float)(cmax - cmin);

            if (red == cmax)
            {
                hue = bluec - greenc;
            }
            else if (green == cmax)
            {
                hue = 2.0f + redc - bluec;
            }
            else
            {
                hue = 4.0f + greenc - redc;
            }

            hue /= 6.0f;

            if (hue < 0)
            {
                hue += 1.0f;
            }
        }

        hsbvals[0] = hue;
        hsbvals[1] = saturation;
        hsbvals[2] = brightness;

        return hsbvals;
    }

    /// <summary><c>Color.getHSBColor</c>.</summary>
    public static JColor FromHsb(float hue, float saturation, float brightness) => new(HsbToRgb(hue, saturation, brightness));

    public bool Equals(JColor? other) => other is not null && other.Value == Value;

    public override bool Equals(object? obj) => obj is JColor other && other.Value == Value;

    public override int GetHashCode() => Value;

    public override string ToString() => $"java.awt.Color[r={RedChannel},g={GreenChannel},b={BlueChannel}]";
}
