# The game protocol

How the YPool client and server talk once a player has signed in over HTTP. It replaced the original Yahoo! Pool
protocol (the `"YAHOO!"` handshake, XOR keystreams, `'o'`/`'d'`/`'e'` frames and Java `DataOutputStream` payloads),
keeping what players see and hear. Up to version 3 it had one message for each of the original's. Since version 4 the
messages about tables are of another kind: a screen asks, the server decides with the proved rules
(`src/Common/Pool/Kernel`), and everyone gets the table as it is now. No screen judges a shot or keeps a game of its
own. The scenario transcripts (`baselines/protocol/transcripts`) and the replays of the recorded Java sessions check
what comes of it. The code is in `src/Common/Protocol`.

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

A table's state, its balls and the cue are written by `TableWire`. Players go by name and times as how long ago they
were, since the two sides share neither numbers nor a clock. `JavaDataWriter` and `JavaDataReader` keep the original's
layout for what is stored in it (the `.ldict` dictionaries) and for comparing with the Java baselines.

## Handshake

| | Bytes |
|---|---|
| client → server | `YPNET` (5 bytes), version (1 byte, now 4) |
| server → client | `YPNET`, the server's version, status: 0 accepted, 1 version not spoken (then the connection closes) |

The client speaks first (as TLS does). A server that gets anything else drops the connection without answering;
one that gets nothing within 15 seconds (`ConnectionLimits.Handshake`) drops it too.
So does one that has too many connections already (`ConnectionGate`), at once.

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
| 6 | Alive | either | (none) |

The room opened as port *p* uses channel *p* + 1. A connection may have several rooms open. A message for a port
that isn't open is ignored.

**Signs of life.** The server sends Alive every 10 seconds (`GameProtocol.SignOfLife`) and the client answers each one,
so that both notice a dead line. The server closes a connection that has said nothing for 40 seconds
(`ConnectionLimits.Silence`). A client that hears nothing for as long gives the line up and tries again by itself, at
growing intervals; one that was asleep first waits for another sign of life.

## Room messages

The first byte is the message's id (`ClientMessageId`, `ServerMessageId`); table messages follow it with the table's
number (a byte, 0–255), but for ResultHeard and GameResult.

### Client to server (`ClientMessage`)

The server decodes each message on the connection's read loop, off the game loop, and refuses it whole if it is
malformed, truncated or has bytes left over: as with a command that failed in the original, its room channel closes.
Messages that arrive while a login is being checked wait for it, in order.

| Ids | Messages |
|---|---|
| 1–8 | Login (cookie, token, agent, language, the login it carries on, the screen's number), Chat, PrivateChat, ErrorReport, SetAvatar, Ping, Pong, Information |
| 11–13 | NewTable (settings, description), Watch, PlayNow |
| 15–22 | Exit, Ban, Mute, DeclineAllInvitations, Ignore, Unignore, FriendsOnly, SetPreference |
| 32–35 | table: Focus, TableChat, Cue (the turn, the ball, how the cue lies, how far it is pulled, the spin mark), Ask |
| 36 | ResultHeard (the result's number) |

**Ask** is everything the rules decide about (`TableCommandKind`): coming, accepting and declining an invitation,
leaving, sitting, standing up, pressing start, confirming that the game is on the screen, striking, putting a ball down,
calling a pocket, choosing a group, racking again, resigning, asking to cancel, agreeing, refusing, ending a game
without the opponent (cancelled or forfeited), who may come, inviting and booting. Its fields are the kind, which
opening of the table, which game and which turn it is meant for, the player it is about (by name), the choice it names
(a seat, ball, pocket, group, privacy or request) and whether the player asks to cancel in order to leave; then, for a
strike, the tip from the ball's centre, the spin and the ball ahead (or -1); for a ball put down, where; for a declined
invitation, why. As it says what it was meant for, one that arrives late can't count for another table, game or turn.

Gone, because the servers read and ignored them: client statuses (`'~'`: screen size, advertising), the numeric
self-test (`0x9F`), the shooter's own shot result (`0x85`: the server trusts its own simulation) and the clock's notices
(`'('`: the server has the clock).

### Server to client (`ServerMessageId`)

| Ids | Messages |
|---|---|
| 1–12 | RoomReady, LoggedIn (name, the login's number), RoomSnapshot, PlayerArrived, Alert, Chat, TableClosed, Flags, Pinged, PingAnswered, ShownOut (why, text), PingDispatched |
| 14–16 | SystemMessage, TableOpened (its opening, settings, description), Avatar |
| 20–30 | PlayerLeft (20), PublicFlags (22), Information, Friends, PrivateChat, Ignored, FriendsOnly, Preference (28), Rating (30) |
| 40–42 | table: Table, Refused (what was asked, why not, whom it was about), Notice (what, who, what they said) |
| 43 | GameResult (its number, the table, its opening, the game, who sat in each seat, the seat that won or -1, whether it was rated) |
| 44–47 | table: TableLog, Focus, TableChat, Cue |

**Table** is a table as the player may know it, after every change (`TableWire.WriteTable`): which opening it is, who may
come, the host, who is there, whether this player is invited or barred and by whom they are invited, and who sits in each
seat or has it kept. Whoever isn't there gets that and whether a game is on, and only when some of it has changed. Whoever
is there also gets the game's number, the turn and how long ago it began, who has pressed start, confirmed, or asked to
cancel, the rules' state (phase, whose turn, groups, ball in hand, called pocket, fouls, the balls on the table), and
what the change did to the balls (`BallsNews`):

- *nothing*;
- *struck*: the ball, the tip, the spin and the ball ahead. Each screen plays the shot itself: the proved physics gives
  every one of them the same shot;
- *stopped*: the balls as they lie now that the shot has been judged. A screen that is still playing it plays it out
  first, unless it is more than 10 seconds behind;
- *now*: the balls as they are at this moment, whatever the screen was showing: for whoever comes in (in the middle of a
  shot with how each ball moves, so that they see the rest of it), after a ball is put down, for a new rack, and for a
  screen whose move was refused.

What the players may not know yet is left out: before both have confirmed a game, nobody is told how the rack or the
break varies.

**Refused** answers an Ask that can't be done, with the reason (`Refusal`). If it was a move, the table as it is follows.

**GameResult** goes to everybody the game concerns, wherever they are in the room, until their screen has answered with
ResultHeard.

**Entering a room.** The original told a newcomer about every player (entered, public flags, avatar), every table
(opened, its watchers, its seats), then the welcome, the ratings, their lists, preferences and flags, each as a
message of its own, and told everyone else about the newcomer in four. Now:

- **RoomSnapshot**, to the newcomer: the players already there (name, avatar, public flags if shown), the newcomer's
  avatar and flags, the tables in play (number, opening, settings, description, then as in Table), the welcome, the newcomer's rating,
  everyone's ratings (the newcomer's last), friends, ignored names, preferences and flags.
- **PlayerArrived**, to everyone else: name, avatar, public flags if shown, rating.

The client applies them by running, in the original's order, the handlers of the messages they replace, so it raises
exactly the events it raised before.

**Leaving it.** A player who is let out, or not let in, is told why in ShownOut (`RoomExit`): sign in again, in the room
on another screen, banned, another version, try again, cut off, the server is closing, no such room. A client whose line
broke comes back by itself. Its Login then names the number of the login it carries on, and the server only lets it in if
the player hasn't come in by their own doing since, on this screen or another. A Login the player asked for (number 0)
always gets in, and shows the other screen out. One that comes by itself without knowing that it has been in (-1) gets in
only if the player isn't there on another screen. For that each screen draws a number for itself as it starts, and sends it
with every Login: the server may still hold a connection of the same screen that has died, after an answer that never
arrived.

Before the server closes, it tells everyone so, and gives that a moment to go out.

Gone, because the server never sent them: voice changes, table property changes, the options and "game running"
prompts, the clock adjustments and the protocol versions. The game history that came with a table's state is gone too
(the client never read it).

## TLS

The protocol has no encryption of its own: a broadcast is encoded once and the same bytes go to everyone. For
privacy the game port speaks TLS (1.2 or 1.3) when the server has a certificate (`Server:CertificatePath`, or the web
side's `Kestrel:Certificates:Default`) or `Https:Enabled` is set, and the desktop client connects with `--tls true`, checking the certificate
strictly (or by its fingerprint, `--fingerprint`). The browser's WebSocket follows its page: `wss` on an `https` site.

## Versions

The handshake carries the version. A change to any message's layout is a new version; a server answers a client of
another version with its own and closes the connection, and the client reports that the versions differ.

| Version | Change |
|---|---|
| 1 | The first. |
| 2 | Rack, sent before a 9-ball game begins, and BreakPower, before every game (`docs/divergences.md` rows 66 and 67). |
| 3 | Strike: the tip is measured from the ball's centre and the point of first contact is gone, both ways. The server refuses a strike the controls can't make and answers with GameState (rows 68 and 81). |
| 4 | Ask, Table, Refused, Notice and GameResult replace the messages about sitting, starting, moves, cancelling, invitations, boots and results: only the server judges. Alive, both ways. ShownOut, and logins with numbers (rows 83 and on). |

## What it saves

Version 1 against the original protocol. (Version 4 was compared with version 3 the same way, with the server's work
alone: 49,500 aim updates and chats take 37.9 ms where 94,500 took 54.2 ms, as a cue and its spin mark now go together;
changes at a table cost about three times as much, as everyone gets the whole table.)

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