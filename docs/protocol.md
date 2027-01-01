# The game protocol

How the YPool client and server talk once a player has signed in over HTTP. At a table a screen asks, the server decides
with the proved rules (`src/Common/Pool/Kernel`), and everyone gets the table as it is now. No screen judges a shot or
keeps a game of its own. The scenario transcripts (`baselines/protocol/transcripts`) and the replays of the recorded Java
sessions check what comes of it. The code is in `src/Common/Protocol`.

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
malformed, truncated or has bytes left over: its room channel closes.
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

**Entering a room** takes one message to the newcomer and one to everyone else:

- **RoomSnapshot**, to the newcomer: the players already there (name, avatar, public flags if shown), the newcomer's
  avatar and flags, the tables in play (number, opening, settings, description, then as in Table), the welcome, the newcomer's rating,
  everyone's ratings (the newcomer's last), friends, ignored names, preferences and flags.
- **PlayerArrived**, to everyone else: name, avatar, public flags if shown, rating.

**Leaving it.** A player who is let out, or not let in, is told why in ShownOut (`RoomExit`): sign in again, in the room
on another screen, banned, another version, try again, cut off, the server is closing, no such room. A client whose line
broke comes back by itself. Its Login then names the number of the login it carries on, and the server only lets it in if
the player hasn't come in by their own doing since, on this screen or another. A Login the player asked for (number 0)
always gets in, and shows the other screen out. One that comes by itself without knowing that it has been in (-1) gets in
only if the player isn't there on another screen. For that each screen draws a number for itself as it starts, and sends it
with every Login: the server may still hold a connection of the same screen that has died, after an answer that never
arrived.

Before the server closes, it tells everyone so, and gives that a moment to go out.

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
