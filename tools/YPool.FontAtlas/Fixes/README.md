# Glyph fixes

Hand-drawn replacements for glyphs that Liberation's hinting rounds badly at the small sizes the client draws text
in: stray pixels (the bulge in 0 that made "1800" read "18(0)"), ragged or doubled strokes, and bars that fill the
whole cell so neighbours touch. The atlas tool bakes them into `glyphs.bin`; the client draws them instead of
FreeType's glyphs. The original drew FreeType's, so tests that compare with its pixels draw those
(`RenderSettings.Original`).

Each file is one face at one pixel size in [BDF](https://adobe-type-tools.github.io/font-tech-notes/pdfs/5005.BDF_Spec.pdf)
(Adobe's Glyph Bitmap Distribution Format), named `face-size.bdf` after the bundled font file:
`LiberationSans-Regular-12.bdf` is Dialog (sans) plain 12. A fix keeps the glyph's advance (`DWIDTH`), so text
measures and lays out the same; only its pixels (`BBX` and `BITMAP`) change.

## Fixing a glyph

1. Export the size, fixes included:

   ```
   dotnet run --project tools/YPool.FontAtlas -- export LiberationSans-Regular 12
   ```

2. Open the `.bdf` in a bitmap font editor ([FontForge](https://fontforge.org), Bits'N'Picas, gbdfed), redraw the
   glyphs, and save it as BDF over `Fixes/LiberationSans-Regular-12.bdf`. Keep each glyph's advance.
3. Drop the glyphs that are FreeType's own, so the file holds only the fixes:

   ```
   dotnet run --project tools/YPool.FontAtlas -- trim
   ```

4. Regenerate the atlas (`dotnet run --project tools/YPool.FontAtlas`) and run the client tests.

The tool fails on a glyph whose advance differs from the font's, a character the font hasn't, or a file for a size
without glyphs in the atlas (its `GlyphSizes`). The files are small enough to edit as text too: each `BITMAP` row is
the pixels in hex, high bit leftmost, from the box's left edge (`BBX width height x y`, y being the box's bottom
from the baseline).

The files are derived from the Liberation fonts, so they are under the same licence (the SIL Open Font License,
`src/Client/Client/Assets/Fonts/OFL.txt`), and they don't use the reserved name Liberation for their family.
