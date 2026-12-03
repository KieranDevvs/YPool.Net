using System;

namespace YPool.Client.Drawing;

/// <summary>A font's style: plain, or bold and/or italic.</summary>
[Flags]
public enum FontStyle
{
    Plain = 0,
    Bold = 1,
    Italic = 2,
}
