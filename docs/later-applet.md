# The later (2009) applet

This port follows the applet in the legacy Java repo (`ygames/newyahoo`, an earlier Yahoo! Pool client). A later
build of the real Yahoo! client survives as `potj.jar` (classes dated 2009-02-24; Internet Archive item
`potj_20220528`, kept at `ygames/archive/potj.jar/`). These notes record how that build differs, so the differences
can be ported later if wanted. Class names below are potj's obfuscated ones (decompiled with Vineflower).

| potj class | This port |
|---|---|
| `y/bl` | `TableControlContainer` (the table window content) |
| `y/am` | `IGamesTable` / `PoolTableWindow` (the generic games table) |
| `y/c` | the pool table's overrides (`PoolTableWindow`) |
| `y/ej`, `y/fa` | `RoomApplet` |
| `y/fj` | `YahooLabel` |
| `y/br` | `YahooImage` |
| `y/bt` | `PoolConsts` (table geometry) |
| `y/fv`, `y/gc` | `PoolMath`, `PoolMath2` |
| `y/db` | `PoolEngine` |
| `y/fq` | `PoolBall` |
| `y/fm` | `PoolSetup` |

## The status line ("It's your turn", "You may move the cue ball…")

Here, and in the earlier applet, the status line is always a bar under the table (in small windows it isn't shown,
only the bubble over the table). The 2009 applet moved it into the banner above the table.

### Which layout

`bl` picks the banner by two applet flags (`ej.f`: tables open in their own window, i.e. `NoPopupTables`; `ej.d()`:
small windows):

| Condition | Banner row | Under the table |
|---|---|---|
| Own window, **not small** (the normal case) | white strip, title picture, **status line beside it** | an empty component, except in a kids' room (`category=kids`), where the status line stays |
| Own window, small | the earlier banner: a 394x64 picture (`/i/<lang>/ga/sx/<game>.gif`) and a 264x60 ad slot | nothing (the pool table drops the status line in small windows, as here) |
| Popup tables | no banner | the status line |

The status text is set on both labels (`am`'s status setter); the banner's one only outside a kids' room. The bubble
over the table is updated as before (only while no game runs).

### The banner layout (not small)

From `bl` (arguments in the toolkit's `Add(component, align, fill, grow, columnSpan, rowSpan, column, row,
marginTop, marginLeft, marginBottom, marginRight)` order, the same in this port):

```
header = new control
header.Add(whiteStrip, 11, 2, 1, 3, 1, 0, 0, 5, 0, 0, 0)        // empty white control, background white
header.Add(titlePicture, 16, 0, 0, 1, 1, 0, 1, 5, 5, 5, 5)       // YahooImage(image, its width, its height, true)
header.Add(statusLabel, 15, 2, 1, 2, 1, 1, 1)                     // YahooLabel("", Center, 500), bold 12 (font list [0])
content.Add(header, 3, 1, 0, 0, false, 0, 0, 0, 0)               // in place of the earlier banner row
```

The title picture is the `titleImagePath` applet parameter, else `/i/us/ga/sl_2/<game>.gif` from the image host. The
applet asked for its width and height while building the layout, but `getImage` loads in the background and nothing
waits for it, so a picture not yet loaded gave a size of -1 and showed nothing. A table window recorded in 2011
(Table 46, "A Face In The Crowd") shows exactly that: no picture, just the bold status text in the cream strip above
the table, its text starting at the table's centre line (where the two seat bars meet), with the page's own HTML ad
above the applet.

### Small windows

The 2009 applet has no "Use small windows" checkbox: `ej.d()` is `screen height < 550`, decided once at start-up.
This port (and the earlier applet) use the checkbox instead (the `games_common_smallwindows` id property, saved with
the account; the room only shows the checkbox while it is off). Either way the choice is made when a table window is
built; the window itself is sized to its content and can't be resized.

### Porting notes

A trial port (reverted) needed:

- `TableControlContainer.CreateControlPanel`: the new banner branch when `NoPopupTables && !IsSmallWindows()`, and
  an empty component in the status line's place under the game area unless `IsKids()`.
- `PoolTableWindow.SetStatusLine`: also set the banner label, unless `IsKids()`.
- `TableTitle.HandleCreateFrame`: no `TableBanner` overlay when the header already lays the picture out.
- Tests: the `GalleryTableTests` table scenes are baselines from the earlier applet, so they would need the earlier
  layout kept behind a switch (the trial used an applet parameter, `status_under_table=true`), or new baselines.

## Physics

The 2009 physics is the same as the earlier applet's, as the legacy repo had it before its 2026 changes: the same
table geometry, math tables, friction and ball constants, engine loop, cushion bounce and rolling/sliding friction.
The only differences are three changes made in the legacy repo in 2026, which this port keeps as bug fixes:

1. `NearFirstCollisionWithinTick` (the "graze shot fix"): potj only uses the plain collision-time formula.
2. Ball-to-ball collision response: potj (and the earlier applet) take the speed along a vector that is never set
   (`proj(x)`, so 0); the 2026 change uses the collision direction (`proj(C)`, here `_direction`).
3. Break-shot detection: potj only checks that more than 5 balls are still racked; the 2026 change also needs the
   hinted ball to be in the rack cluster (`IsRackClusterBall`).

The ball's strike setup and rolling code were not compared line by line.
