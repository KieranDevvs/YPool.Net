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
| `run_applet.sh` | Runs `AppletHost` against the YPool server with the usual applet parameters. |
| `RobotDriver.java` | The same script commands for any X window (drives the C# desktop client). |
| `gen_pool_images.py` | Regenerates `src/Client/Client/Pool/YahooPoolImageList.Data.cs` from the legacy Java source. |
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
curl -d "username=alice&password=pw1234&confirm_password=pw1234" http://127.0.0.1:5080/applet/register
```

## Comparing

Java and C# are compared pixel for pixel at 1× with antialiasing off (the applet's look). The drawing layer
reproduces AWT's rasterisation exactly for rectangles, lines, polygons, filled ovals and round rects, oval outlines
(`JavaPathRenderer`, a port of OpenJDK's native `ProcessPath.c` draw mode; checked by `OvalTests` on every size up
to 50×50, subdivided large ovals and 400 clipped ones), and text advances and metrics exactly; text glyphs can
differ by a pixel in a few accented characters (FreeType versions).

## Live comparisons

`LiveRoomTests` sign a headless C# room in against a running server and compare it with a Java screenshot of the
same state (opt in with environment variables; skipped otherwise):

```sh
# Java reference shots: rig/room_java.txt (signed-in room) and rig/table_java.txt (Create Table → Start)
YPOOL_LIVE_PORT=12998 YPOOL_LIVE_WEB=http://127.0.0.1:5080/ YPOOL_LIVE_OUT=/tmp \
YPOOL_LIVE_JAVA=room_java.png YPOOL_LIVE_JAVA_TABLE=table_java.png \
YPOOL_LIVE_TABLE_MESSAGE="<the top strip message in the Java shot>" \
dotnet test tests/Client.Tests --filter "FullyQualifiedName~LiveRoomTests"
```

Current state: the signed-in room and a new table both match at 0 pixels.

`OvalTests` uses `ovals.ops` (generated: every size, large and clipped ovals; `push x y w h` / `pop` run
`g.create(x, y, w, h)`), rendered by `Primitives.java`.

`TableWindowTests` runs two headless room applets against the real game server over TCP (no setup needed):
create, join, sit, start, a full shot on both tables, chat and leave.
