# The game protocol

How the YPool client and server talk once a player has signed in over HTTP. It replaced the original Yahoo! Pool
protocol (the `"YAHOO!"` handshake, XOR keystreams, `'o'`/`'d'`/`'e'` frames and Java `DataOutputStream` payloads),
keeping what every message *means* exactly as it was: what players see and hear is unchanged, which the scenario
transcripts (`baselines/protocol/transcripts`, recorded on the original protocol) and the replays of the recorded
Java sessions check. The code is in `src/Common/Protocol`.

The same bytes go over TCP (the desktop client, port 11998 by default), TLS (when the server has a certificate)
and the binary messages of a WebSocket (`/game`, for the browser), where message boundaries mean nothing.

## Encoding

`WireWriter` writes and `WireReader` reads:

| Kind | Encoding |
|---|---|
| byte, boolean | one byte (booleans 0 or 1; anything else is refused) |
| integer (`WriteInt`, `WriteShort`, `WriteLong`) | zig-zag (`(n << 1) ^ (n >> 31)`, so small negatives are small), then LEB128: 7 bits a byte, low bits first, the high bit set on every byte but the last. Values under 64 in magnitude take one byte; a 16.16 table coordinate at most four. Overlong forms and overflow are refused. |
| count (`WriteCount`) | unsigned LEB128; readers bound it (by what's left, or a limit) before allocating anything |
| fixed-width (`WriteInt32`, `WriteInt64`, `WriteFloat`) | little-endian, for values with no small magnitude: seeds and random state |
| text | its byte count (a count, at most 65,535), then UTF-8. A lone surrogate, which .NET strings may hold, is written as its own three bytes rather than replaced, so every string comes back exactly as it was sent. Malformed UTF-8, overlong forms and a surrogate pair written as two halves are refused. |

Game state (`PoolGame.Write`, the balls with their cached vectors, the rules) and shot results are written through
the same interface (`IWireWriter`), so they get the compact encoding on the wire. `JavaDataWriter` and
`JavaDataReader` keep the original's layout for what is stored in it (the database's game records, the `.ldict`
dictionaries) and for comparing with the Java baselines.

## Handshake

| | Bytes |
|---|---|
| client → server | `YPNET` (5 bytes), version (1 byte, now 1) |
| server → client | `YPNET`, the server's version, status: 0 accepted, 1 version not spoken (then the connection closes) |

The client speaks first (as TLS does). A server that gets anything else drops the connection without answering;
one that gets nothing within 15 seconds (`GameConnection.HandshakeTimeout`) drops it too.

## Frames

Then each side sends frames: **length** (a count: the bytes after it), **channel** (a count), **payload**. A client
frame over 1 MiB, a server frame over 16 MiB, an empty frame or a malformed length ends the connection, as soon as
the length has arrived.

Channel 0 carries control messages (first byte, then fields):

| Id | Name | Direction | Fields |
|---|---|---|---|
| 1 | Open | client → server | room name (text) |
| 2 | Opened | server → client | room name, port (count) |
| 3 | Close | either | port |
| 4 | Failed | server → client | why (text) |
| 5 | Exit | client → server | (none; the server closes the connection) |

The room opened as port *p* uses channel *p* + 1. A connection may have several rooms open. A message for a port
that isn't open is ignored.

## Room messages

The first byte is the message's id (`ClientMessageId`, `ServerMessageId`); table messages follow it with the table's
number (a byte, 0–255). Fields keep the ranges and signedness the original read them with: seats, privacy levels and
avatars are bytes (seats and privacy signed), table numbers unsigned.

### Client to server (`ClientMessage`)

The server decodes each message on the connection's read loop, off the game loop, and refuses it whole if it is
malformed, truncated or has bytes left over: as with a command that failed in the original, its room channel closes.
Messages that arrive while a login is being checked wait for it, in order.

| Ids | Messages |
|---|---|
| 1–22 | Login (cookie, token, agent, language), Chat, PrivateChat, ErrorReport, SetAvatar, Ping, Pong, Information, JoinTable, LeaveTable, NewTable (properties, in order), Watch, PlayNow, DeclineInvitation, Exit, Ban, Mute, DeclineAllInvitations, Ignore, Unignore, FriendsOnly, SetPreference |
| 32–43 | table: Focus, Robot, StartGame, TableChat, Stand, Boot, Sit, CancelResponse, Invite, Resign, Privacy, CancelRequest |
| 48–55 | pool table: Cue (tip, offset, power), English, Strike (ball, hint ball, cue tip, english offset, first contact), Reset, CallPocket, TimeExpired, SelectGroup, PlaceBall |

Gone, because the servers read and ignored them: client statuses (`'~'`: screen size, advertising), the numeric
self-test (`0x9F`), the shooter's own shot result (`0x85`: the server trusts its own simulation), the untimed
clock's "time ran out" notice (`'('`), keep-alives, and the turn numbers in strikes and time-outs.

### Server to client (`ServerMessageId`)

| Ids | Messages |
|---|---|
| 1–30 | RoomReady, LoggedIn, RoomSnapshot, PlayerArrived, Alert, Chat, TableClosed, Flags, Pinged, PingAnswered, PlayerJoinedTable, PingDispatched, PlayerLeftTable, SystemMessage, TableOpened, Avatar, TablePrivacy, Booted, Seat, PlayerLeft, InvitationDeclined, PublicFlags, Information, Friends, PrivateChat, Ignored, FriendsOnly, Preference, Invited, Rating |
| 40–52 | table: TableLog, Focus, Host, SeatAvatar, SitBegin, CancelRequested, Resigned, GameState (the whole game, then the finished game count), Begin, TableChat, Stood, Sat, Cancelled |
| 56–64 | pool table: Cue, English, Strike, Reset, GroupSelected, PocketCalled, TimeExpired, BallPlaced, ShotResult |

**Entering a room.** The original told a newcomer about every player (entered, public flags, avatar), every table
(opened, its watchers, its seats), then the welcome, the ratings, their lists, preferences and flags, each as a
message of its own, and told everyone else about the newcomer in four. Now:

- **RoomSnapshot**, to the newcomer: the players already there (name, avatar, public flags if shown), the newcomer's
  avatar and flags, the tables in play (number, properties, watchers, seats), the welcome, the newcomer's rating,
  everyone's ratings (the newcomer's last), friends, ignored names, preferences and flags.
- **PlayerArrived**, to everyone else: name, avatar, public flags if shown, rating.

The client applies them by running, in the original's order, the handlers of the messages they replace, so it raises
exactly the events it raised before.

Gone, because the server never sent them: voice changes, table property changes, the options and "game running"
prompts, keep-alives, the clock adjustments and the protocol versions. The game history that came with a table's
state is gone too (the client never read it), and so are the constant prefixes the cue (20) and english (8) carried.

## TLS

The protocol has no encryption of its own: a broadcast is encoded once and the same bytes go to everyone. For
privacy the game port speaks TLS (1.2 or 1.3) when the server has a certificate (`Server:CertificatePath`, or the web
side's `Kestrel:Certificates:Default`), and the desktop client connects with `--tls true`, checking the certificate
strictly. The browser's WebSocket follows its page: `wss` on an `https` site.

## Versions

The handshake carries the version. A change to any message's layout is a new version; a server answers a client of
another version with its own and closes the connection, and the client reports that the versions differ.

## What it saves

Measured with `tools/YPool.ProtocolBench` on one machine (Windows 11, .NET 10, Release), on the commit before the
change and after it: 150 tables of four players (two seated, two watching), 600 clients in one room, 300 rounds of
aim updates and 100 room chats.

**The server's work alone** (`-- loop`: one thread, real clients wired straight to the server's sessions, tiered
compilation off for steady numbers; three runs each):

| | legacy | game protocol |
|---|---:|---:|
| 600 players entering the room | 210–228 ms, 161 MB allocated | 34–44 ms, 9.7 MB |
| queued to their clients | 16.2 MB | 4.1 MB |
| 94,500 aim updates and chats | 370–600 ns each, 16.6 MB allocated | 222–231 ns each, 7.2 MB |
| queued to the tables | 8.3 MB | 5.4 MB |

**End to end** (the real server and clients over loopback TCP; three runs each):

| | legacy | game protocol |
|---|---:|---:|
| entering: game loop busy | 762–810 ms | 83–84 ms |
| entering: process CPU (server and clients) | 6.6–8.1 s | 0.6–0.9 s |
| entering: bytes to clients | 26.1 MB | 4.4 MB |
| entering: allocated | 689–760 MB | 157 MB |
| tables, seats, start: game loop busy | 231–464 ms | 134–145 ms |
| tables, seats, start: process CPU | 3.2–4.0 s | 0.8–1.2 s |
| tables, seats, start: bytes to clients / to the server | 11.6 MB / 97 KB | 7.5 MB / 7 KB |
| aim and chat: bytes to clients / to the server | 12.6 MB / 2.6 MB | 7.4 MB / 1.4 MB |
| aim and chat: allocated | 134–141 MB | 98–109 MB |

The aim phase's game-loop time end to end is the same within noise (it is bound by the benchmark's one thread
polling 600 clients); the server-only run is the measure of its cost. Codec hot paths (`-- codec`): decoding an aim
update 84 ns, building its relay 45 ns (no allocation).

Where it comes from:

- **No keystream:** the original XORed every byte, separately for every recipient of a broadcast.
- **Encode once, copy into each connection's batch:** server messages are built into pooled writers, and a
  connection's messages from one burst of the game loop's work go out in one write.
- **Decode off the game loop:** a connection decodes and checks each message on its read loop; the game loop gets
  typed messages through closure-free work items.
- **Fewer, smaller messages:** varint frames (2–3 bytes instead of 7), compact fields, one snapshot on entering a
  room, and nothing the other side ignored.