using System;
using SkiaSharp;

namespace YPool.Client.Drawing;

/// <summary>An immutable sRGB colour with the original's named colours and arithmetic.</summary>
public sealed class RgbColor : IEquatable<RgbColor>
{
    private const double Factor = 0.7;

    public static readonly RgbColor White = new(255, 255, 255);
    public static readonly RgbColor LightGray = new(192, 192, 192);
    public static readonly RgbColor Gray = new(128, 128, 128);
    public static readonly RgbColor DarkGray = new(64, 64, 64);
    public static readonly RgbColor Black = new(0, 0, 0);
    public static readonly RgbColor Red = new(255, 0, 0);
    public static readonly RgbColor Pink = new(255, 175, 175);
    public static readonly RgbColor Orange = new(255, 200, 0);
    public static readonly RgbColor Yellow = new(255, 255, 0);
    public static readonly RgbColor Green = new(0, 255, 0);
    public static readonly RgbColor Magenta = new(255, 0, 255);
    public static readonly RgbColor Cyan = new(0, 255, 255);
    public static readonly RgbColor Blue = new(0, 0, 255);

    /// <summary>ARGB, as <c>getRGB()</c>.</summary>
    public int Value { get; }

    /// <summary><c>new Color(int rgb)</c>: opaque, the top byte is ignored.</summary>
    public RgbColor(int rgb) => Value = unchecked((int)0xff000000) | rgb;

    /// <summary><c>new Color(int argb, boolean hasAlpha)</c>.</summary>
    public RgbColor(int argb, bool hasAlpha) => Value = hasAlpha ? argb : unchecked((int)0xff000000) | argb;

    public RgbColor(int red, int green, int blue, int alpha = 255)
    {
        Check(red);
        Check(green);
        Check(blue);
        Check(alpha);
        Value = (alpha & 0xff) << 24 | (red & 0xff) << 16 | (green & 0xff) << 8 | blue & 0xff;
    }

    /// <summary><c>new Color(float r, float g, float b)</c>.</summary>
    public RgbColor(float red, float green, float blue)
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
    private RgbColor? _brighter;
    private RgbColor? _darker;

    /// <summary><c>Color.brighter()</c>.</summary>
    public RgbColor Brighter() => _brighter ??= ComputeBrighter();

    private RgbColor ComputeBrighter()
    {
        var red = RedChannel;
        var green = GreenChannel;
        var blue = BlueChannel;
        var alpha = AlphaChannel;
        var minimum = (int)(1.0 / (1.0 - Factor));

        if (red == 0 && green == 0 && blue == 0)
        {
            return new RgbColor(minimum, minimum, minimum, alpha);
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

        return new RgbColor(Math.Min((int)(red / Factor), 255), Math.Min((int)(green / Factor), 255), Math.Min((int)(blue / Factor), 255), alpha);
    }

    /// <summary><c>Color.darker()</c>.</summary>
    public RgbColor Darker() => _darker ??= new RgbColor(Math.Max((int)(RedChannel * Factor), 0), Math.Max((int)(GreenChannel * Factor), 0), Math.Max((int)(BlueChannel * Factor), 0), AlphaChannel);

    /// <summary>
    /// <paramref name="from"/> mixed with <paramref name="to"/>: <paramref name="amount"/> 0 is
    /// <paramref name="from"/>, 1 is <paramref name="to"/> (clamped). Opaque; channels truncated.
    /// </summary>
    public static RgbColor Blend(RgbColor from, RgbColor to, float amount)
    {
        amount = Math.Clamp(amount, 0.0F, 1.0F);
        var red = (int)(from.RedChannel * (1.0F - amount) + to.RedChannel * amount);
        var green = (int)(from.GreenChannel * (1.0F - amount) + to.GreenChannel * amount);
        var blue = (int)(from.BlueChannel * (1.0F - amount) + to.BlueChannel * amount);

        return new RgbColor(red, green, blue);
    }

    /// <summary><c>Color.HSBtoRGB</c>.</summary>
    public static int HsbToRgb(float hue, float saturation, float brightness)
    {
        var red = 0;
        var green = 0;
        var blue = 0;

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
    public static RgbColor FromHsb(float hue, float saturation, float brightness) => new(HsbToRgb(hue, saturation, brightness));

    public bool Equals(RgbColor? other) => other is not null && other.Value == Value;

    public override bool Equals(object? obj) => obj is RgbColor other && other.Value == Value;

    public override int GetHashCode() => Value;

    public override string ToString() => $"RgbColor(R={RedChannel}, G={GreenChannel}, B={BlueChannel})";
}
