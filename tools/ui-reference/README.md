# UI reference rig

Screenshots of the original Java applet, for pixel comparisons with the C# client. Everything runs headless on
Linux under Xvfb. It needs the legacy Java repo (`ygames`): `$YPOOL_LEGACY_REPO`, or a `ygames` folder next to this
repo.

## Pieces

| File | What |
|---|---|
| `fonts.conf` | fontconfig file that maps Java's logical fonts to the Liberation fonts (Arial / Times New Roman / Courier New metrics, as on Windows). Run Java with `FONTCONFIG_FILE=<this>`. **Delete `~/.java/fonts` after changing it**: Java caches the mapping. |
| `FontGolden.java` | Prints AWT font metrics for the logical fonts → `baselines/ui/awt_font_metrics.txt.gz`. |
| `Primitives.java` | Renders `baselines/ui/primitives.ops` (drawing operations) with AWT's non-antialiased loops → `primitives.png`. |
| `Gallery*.java` | Builds toolkit scenes with the real Java widget classes and screenshots them → `baselines/ui/gallery/*.png`. The C# `Gallery*Tests` build the same scenes. The applet dictionary comes from the legacy repo (`-Dypool.ldict=<file>` to override). |
| `AppletHost.java` | Runs the applet in an undecorated frame at (0,0) and takes a command script on stdin (click, type, key, wait, shot, window, windows). |
| `run_applet.sh` | Runs `AppletHost` with the usual applet parameters. It signs in through the YPool server, but can't enter a room: the game's protocol is another now. |
| `RobotDriver.java` | The same script commands for any X window (drives the C# desktop client). |
| `../YPool.Bot` | A scripted player (Client.Core) to set up server state: chat, create tables, sit, start. |

## Setting up

From the repo root:

```sh
LEGACY=${YPOOL_LEGACY_REPO:-../ygames}
RIG=tools/ui-reference/rig            # build output (git-ignored); run_applet.sh uses the same default
mkdir -p $RIG/javaclient $RIG/host
# Java client classes (the Java sources are ISO-8859-1 on the legacy main branch, UTF-8 on dotnet-port)
find $LEGACY/newyahoo/WEB-INF/src/y $LEGACY/newyahoo/WEB-INF/src/common -name '*.java' > /tmp/src.txt
javac -nowarn -encoding UTF-8 --release 8 -sourcepath $LEGACY/newyahoo/WEB-INF/src:baselines/java-harness/stubs \
  -cp "$LEGACY/lib/*" -d $RIG/javaclient @/tmp/src.txt
javac -d $RIG/host tools/ui-reference/*.java -cp $RIG/javaclient
Xvfb :99 -screen 0 1600x1200x24 &
# The YPool server on the rig's ports (game 12998, HTTP 5080), then register test players:
dotnet run --project src/Server -- --Server:Port 12998 &
curl -d "username=alice&password=reference-rig&confirm_password=reference-rig" http://127.0.0.1:5080/applet/register
```

## Comparing

Java and C# are compared pixel for pixel at 1× with antialiasing off (the applet's look). The drawing layer
reproduces AWT's rasterisation exactly for rectangles, lines, polygons, filled ovals and round rects, oval outlines
(`PathRenderer`, a port of OpenJDK's native `ProcessPath.c` draw mode; checked by `OvalTests` on every size up
to 50×50, subdivided large ovals and 400 clipped ones), and text advances and metrics exactly; text glyphs can
differ by a pixel in a few accented characters (FreeType versions).

## Tests that use it

`LiveRoomTests` can sign a headless C# room in against a running server and save a picture of it, or compare it with a
screenshot you have: the comment at its top lists the environment variables. It is skipped without them. Taking new
screenshots of a signed-in room from the applet needs the original Java server.

`OvalTests` uses `ovals.ops` (generated: every size, large and clipped ovals; `push x y w h` / `pop` run
`g.create(x, y, w, h)`), rendered by `Primitives.java`.
