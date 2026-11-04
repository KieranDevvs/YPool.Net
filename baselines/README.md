# Baselines: what the C# code is tested against

These are reference recordings taken from the original Java code. `YPool.Common`
must reproduce `physics/` **bit-for-bit**. The server and the client core must
reproduce the protocol recordings in `protocol/`.

The scripts that regenerate them need the legacy Java repo (`ygames`, with
`newyahoo/` and `lib/`). They look for it in `$YPOOL_LEGACY_REPO`, or in a
`ygames` folder next to this repo.

| Folder | Contents |
|---|---|
| `java-harness/` | Java tool that drives the legacy physics and writes the traces |
| `physics/po/` | Golden traces for Pool (`common.po`, 16.16 fixed point): 24 scenarios, 303 shots, 54,901 ticks |
| `physics/server-physics.txt` | Not from the Java code: digests of the C# physics in the server's own configuration (`ServerPhysicsTests`), 2,800 made-up shots and the ticks between them, every tick's state and caches included. Pins the physics while it is optimised; `tools/YPool.PhysicsBench` times the same shots. |
| `capture/` | Recording TCP proxy and applet pages for capturing real client/server sessions |
| `protocol/` | Captured sessions (`.ycap`). `pool_session_20261025_001243.ycap` is the reference session; `*.frames.txt` is its decode by the Python decoder. |
| `java-compat/golden.txt` | Values from the Java runtime for the compatibility primitives and serialised game state (`harness.CompatGolden`) |
| `shots/` | Shot recorder exports kept as regression data (not from the Java code). `ypool-shots-teleport-repro.json` is the reproduction of the settle-timing desync (divergences row 39), recorded before the fix and before the code-style renames; `ShotCaptureCompatibilityTests` checks it still loads and replays (as the current physics plays it). `ypool-shots-pass-through-repro.json` is a training shot in which ball 15 slid through ball 2 (divergences row 44); `BallPassThroughTests` replays it. `ypool-shots-rail-repro.json` has two training shots where the server's result arrived before the client's pocketed ball reached the rail (divergences row 45); `RailTests` plays them. |

Pool2 (`common.po2`) is out of scope for now. `Po2Sim` is kept so it can be revisited.
Run with `VARIANTS="po po2"` (sh) or `-Variants po,po2` (ps1). See "Findings" for why it is parked.

## Regenerating the Java-compat golden file

```sh
java -cp <legacy classes>:<harness classes> harness.CompatGolden ../java-compat/golden.txt
```

It is deterministic, and a run is byte-identical to the committed file. It records:
- `java.util.Random` and `_cls159` sequences
- `writeUTF` and `DataOutputStream` bytes
- Java float/int casts and `Math.rint`/`round`
- a seeded sweep of 4,000 `PoolMath`/`PoolMath2` calls
- `Pool.write` / `PoolData.write` bytes for each game type, after setup and after a break

## Regenerating the physics traces

```sh
cd baselines/java-harness
./run-traces.sh ../physics 120              # Linux/macOS, JDK 8+
# Windows PowerShell:  .\run-traces.ps1 -Out ..\physics
gzip -n -9 ../physics/po/*.trace
```

The script compiles the legacy repo's `newyahoo/WEB-INF/src` against `stubs/`. The stubs are five
placeholder `javax.servlet` classes, used only by `core.Initializer`. It then
compiles the harness and runs each scenario in its own JVM with a timeout, so a
physics hang is recorded instead of blocking the run. Output is deterministic:
running it twice gives byte-identical files.

### How a scenario runs (mirrors the server)
1. `new Pool()` → `initialize(props, noopHandler, 2)` → `setup()`. Then set
   `running = true`, `m_turn = 0`, `m_currentState = 0`.
   - The handler is a no-op proxy, as on the server, whose `PoolHandler` getters are stubs.
   - For 9-ball, the rack shuffle (`Math.random()`, which cannot be seeded) is replaced
     with the same algorithm driven by `java.util.Random(0x9BA11)`. The `init` line
     records the rack, so C# never has to reproduce the shuffle.
2. For each shot:
   1. If the game wants a group choice (`m_currentState == 3`), call `selectType(1024)`.
   2. If the cue ball is pocketed, place it with `doUpdatePB` at the first legal spot.
   3. Call `doStrike(turn, white, cueDist, english, firstColl, collBall)`.
   4. Call `poolEngine.handleTimer(15)` once per tick until `movingExist()` is false.
      The server drives the engine the same way through a 15 ms `ReverseClock`.
   5. Apply the rules exactly as the server does: `doNotifyTStat(pool.tj(), false)`.
3. When a game ends, re-rack (`newgame`) and continue. This lets the fuzz scenarios cover many shots.

Shots are aimed by angle, at a ball (with optional cut), at a point, or at the nearest
ball. Fuzz shots come from a seeded `java.util.Random`. When `hint=true`, the harness
ray-casts the first ball contact and passes it as `firstColl`/`collBall`, as the
client's aimer does. **C# tests replay the exact native inputs from the `input`
line and never recompute them.**

## Trace format (`*.trace.gz`, ASCII, one record per line)

```
YPOOL-TRACE 1
variant po
scenario <name>
game 8ball|9ball|training|9training
init <STATE>                     state after setup()
rules <RULES>
newgame before shot N            (then init/rules again)
select type=1024 ok=<bool>
place index=I x=<px> y=<px>      cue-ball-in-hand placement (doUpdatePB, pixels)
shot N aim=… power=… english=x,y hint=<bool>   (human-readable intent)
input turn=T index=I cueDist=AAAAAAAA,BBBBBBBB english=…,… firstColl=…,… collBall=C accepted=<bool>
t <tick> <crc32>                 CRC-32 (java.util.zip.CRC32 / IEEE) of the STATE BYTES after that tick
snap <tick> <STATE>              full state every 25 ticks
stop ticks=N [TIMEOUT]
final <STATE>                    state when motion stopped
rules <RULES>                    after doNotifyTStat
after <STATE>                    state after rules (may re-spot the cue ball, etc.)
end shots=N
HANG timeout=Ns                  only if the engine never returned (appended by the runner)
```

All `input` values are the exact 16.16 fixed-point ints passed to `doStrike`, in hex.
`place` coordinates are pixels, converted with `PoolMath.floatToYInt((float)px)`.

**STATE** is one space-separated entry per ball, in index order:
```
i:x,y,slot,vel.a,vel.b,wX.a,wX.b,h.a,h.b,h.vel,sliding,VEL_CACHE,WX_CACHE,H_CACHE
CACHE = cos/sin/abs/flags        flags: bit0 angleChanged, bit1 absChanged
```
Ints are 32-bit two's-complement hex, `slot` is signed decimal (-1 = on table),
`sliding` is 0/1.

**STATE BYTES** (the CRC input) are the same fields as big-endian
`DataOutputStream` writes, per ball in index order:
`int x, int y, byte slot, int vel.a, int vel.b, int wX.a, int wX.b, int h.a, int h.b, int h.vel`,
then for each of vel, wX, h: `int cos, int sin, int abs(e), byte flags`, then
`boolean sliding`. That is 77 bytes per ball.

**RULES:** `running turn turnNum state type0 type1 aimInit slot turnChanged firstColl sideColl pocketed=[…]`.

## Findings that affect the port

1. **The vectors carry hidden state between ticks.** `YIVector` (po) caches
   `cos`/`sin`/`abs` behind `angleChanged`/`absChanged` dirty flags, and several
   operations deliberately (or buggily) leave the cache stale. For example, `mul(f)`
   only marks `abs` dirty when `|f| > 1`, and `add(float)` moves along the
   *cached* direction. Later physics depends on these stale values, so the C# port
   must copy the cache semantics exactly. That is why the caches are in STATE.
2. **`setup.getState()` has side effects.** It re-spots the cue ball after a lone
   scratch. Never call it just to inspect the rules.
3. **The legacy code has `Math.random()` bugs.**
   - `TrainingSetup` and `NineBallTrainingSetup` use `(int) Math.random() * 6 + 1`,
     which is always 1 because of cast precedence.
   - The 9-ball rack shuffle uses unseeded `Math.random()`.
   - Port these to an injectable RNG, and keep the always-1 behaviour unless it's
     deliberately fixed.
4. **`common.yutils._cls159` is a copy of `java.util.Random`'s LCG** (with
   `cy(n) = (next32 & 0x7fffffff) % n`). It is seeded from the table timestamp and
   picks who breaks. Reimplement it exactly.
5. **`TrainingSetup.getWhiteBall()` is always null.** Training lets you strike ball 0.
6. **Pool2 (`common.po2`) is not viable as-is.** In the harness, 16 of 23 scenarios
   never finished:
   - every hard break
   - every 9-ball game, before the first shot
   - random 8-ball games, straight after the break

   The cause is an endless loop in `PoolBall.Kv`'s out-of-bounds fix-up, which would
   also tie up the server's game thread. It is parked; see the port plan.
7. **The client changes the opening break before sending it** (`YahooPoolTable.strike`):
   a ±10 random power jitter, then a ×1.4 pull-back boost. Only the final `cueDist`
   goes over the wire, and the server replays it. `8ball_break_boosted` covers the
   boosted range (power 168).

## Protocol capture

There is no MySQL in the cloud workspace, so sessions are captured on a working
local stack (Tomcat 9 + MySQL 8, as in `README_restored.md`):

Start Tomcat and MySQL as usual, then double-click `capture\start_capture.cmd`. It:
- finds appletviewer (JDK 8) and a Java 11+ runtime
- finds the legacy repo and checks that its `newyahoo\client.jar` exists and port 11998 is listening
- starts the recording proxy and two clients (`marsh8472` and `player2`)
- lists the actions to play through
- writes `protocol\pool_session_<timestamp>.ycap` when both windows close

To do it by hand:

```bat
cd baselines\capture
java CaptureProxy.java 21998 127.0.0.1 11998 ..\protocol\pool_session.ycap
rem In another window, from the legacy repo's newyahoo folder (the applet loads its dictionaries from there):
cd ..\..\..\ygames\newyahoo
appletviewer -J-Djava.security.policy=..\ny\pool.policy ..\..\YPool.Net\baselines\capture\pool_capture.html
appletviewer -J-Djava.security.policy=..\ny\pool.policy ..\..\YPool.Net\baselines\capture\pool_capture_player2.html
```

`pool_capture*.html` are `newyahoo/pool_test.html` with three changes: the port
points at the proxy (21998), packet logging is on, and `codebase` is
`../../../ygames/newyahoo/` (the legacy repo next to this one; the script
rewrites it to wherever the legacy repo is).

**`.ycap` format:**
```
YCAP 1
target <host:port> listen <port> started <date>
conn <id> open t=<ms>
<id> C>S t=<ms> <hex bytes>      client to server chunk, as read from the socket
<id> S>C t=<ms> <hex bytes>      server to client chunk
conn <id> <dir> closed t=<ms>
```
Chunks are raw TCP reads, not protocol messages. Phase 3/4 tests reassemble the
stream and decode the `o`/`f`/`c`/`d`/`e` frames (`y.net.YahooSocket.processMessages`).

### Reference session: `protocol/pool_session_20261025_001243.ycap`

Recorded on 2026-10-25 against the local Tomcat 9 + MySQL 8 stack, with two
accounts (`capture1` and `capture2`) in room `beginner_lounge`. It covers:
- login cookie
- room chat
- creating and joining an 8-ball table
- about 10 strikes, with the cue and English updates between them
- leaving the table and exiting

It is 2 connections, about 22 KB and about 500 frames. Decode it with:

```sh
python baselines/capture/ycap_decode.py baselines/protocol/pool_session_20261025_001243.ycap [--hex]
```

**Transport findings (port these exactly; phase 3/4 tests replay this file):**
- **Handshake:**
  - The server sends `"YAHOO!"` and then `int32 k1, int32 k2` (`sendAlgorithm(decodeKey, encodeKey)`).
  - The client replies `'Y'`.
- **Encryption:**
  - Every later byte is XORed with a keystream: `key = key * 83` (int32 wraparound), then `byte ^= (byte) key`.
  - Client to server uses `k1`; server to client uses `k2`.
  - The keys are random in the range 0–255, so this is obfuscation, not security.
- **Frames:**
  - `'o' UTF(yport)`: open a room. The server answers `'o' UTF(yport) int32 port`.
  - `'d' int32 port uint16 len payload` and `'e' int32 port int32 len payload`: data.
  - `'f' UTF`: open failed.
  - `'X'`: exit.
  - `'c'`: close. Client to server it is `int32 port`. Server to client it is `uint16(4) int32 port`. The extra length prefix is a legacy server quirk that the client never reads.
- **Payloads:**
  - Payloads start with a one-byte message code, e.g. `'+'` (table message: table index, then command), `'='`, `'C'` (chat) or `'~'` (client info).
  - Strikes are table command `0x82`, the low byte of `'\uFF82'` in `y.po.YahooPoolTable.strike`.
- **Unknown rooms:** an `'o'` for a yport that isn't in `pool_rooms` gets no reply at all
  (`YahooServerConnection.handleOpen` just returns), so the client hangs on "Attempting to connect".
  The C# server should send `'f'` instead, and record that in `docs/divergences.md`.
- **The client version is checked.** After login the server compares the SHA-256 of `client.jar`, which the
  client sends inside the agent string (`|rph-client-hash=`), with the copy published in the launcher folder.

