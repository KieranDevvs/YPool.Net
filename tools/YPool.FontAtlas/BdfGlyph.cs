namespace YPool.FontAtlas;

/// <summary>A glyph of a <see cref="BdfFont"/>: its character, advance and pixels, and the line it starts on.</summary>
internal sealed record BdfGlyph(char Character, int Advance, MonochromeGlyph Glyph, int Line);
