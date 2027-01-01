# Proving the ball physics and the game rules

The plan for replacing the physics fuzzer with machine-checked proofs, and for proving the game rules built on it. Status: the
rules are settled, and proved as far as "Where it stands" says, about the kernel in `src/Common/Pool/Kernel`. The game runs on it: the balls, the
scoring, the rules around the game and the controls. Phases 0 to 4 are done; phase 5 waits for a decision.

## What "proved" will mean

A proof covers the rules written down, for every possible table and strike. It says nothing about a rule nobody wrote.
So the list of theorems below is the real contract, and it is the part to review most carefully.

Still trusted, not proved: the proof tool and its solver, the C#-to-proof translator (tested, see phase 3), and the
.NET compiler, runtime and CPU.

## Where it stands

On 24 December 2026:

- **The rules:** T1 to T47 below. The last five looks for a missing rule, in each half, found none. T47 came after them, from playing the game: no rule had
  said where a ball is drawn.
- **The kernel:** the physics, the rules, the controls and what each screen shows, rewritten in C# as phase 2 describes, with the fix items that live
  there built in. It is in `src/Common/Pool/Kernel`.
- **In the game:** all of it runs on the kernel. The server judges every shot and answers every request by the rules, and each screen is told what the
  table is and plays its shots. The items below are fixed, and rows 54 to 109 of `docs/divergences.md` say what changed. What is left: 19, 34 and 78
  are design choices, 115 is part of the cue spin, 5 was proof work, 98 is a list of documents, and of 73 the box "Instant messages from friends
  only", which still blocks everybody, as there is no list of friends.
- **Its speed:** a tick with balls rolling takes 0.78 µs at the server, rules and rail included, where the old engine alone took 0.32, and a whole shot
  158 µs, where it took 63. That is one core for some 19,000 tables with balls rolling, not counting what is sent. The browser hasn't been measured.
- **The fixes were tested:** the items inside the kernel by the proofs, as said below. For those outside it the fixes were written first and their tests
  after, so 92 bugs were put back in the finished game, one at a time, to see that a test fails. Where none did, the test was added or mended.
- **The server's own faults** that turned up on the way, items 116 to 122, 128 and 129, have nothing to do with the balls or the rules. They are fixed too.
- **The translations** are by Claude, checked for their placeholders, spaces and length, and by nobody who speaks the languages.
- **The proofs:** `proofs/README.md` says which theorem proves which rule, with the exact numbers, and `proofs/check.ps1` checks them all.
- **What isn't proved:** that no shot ever reaches T8's limit of 61 seconds, that no guard ever acts, and T7's limit once a shot adds up to more
  than 45 px a tick (3% of random shots; no ball came near any of the three). And the parts of T16, T28, T35, T40, T43, T45 and T46 that lie
  outside the kernel, such as connections and delays. `proofs/README.md` lists them.
- **The proofs were tested:** 80 changes that put fixed bugs back, one at a time, each make a proof fail. At first three went unnoticed
  (24, 54 and 89), and random mistakes in the controls showed that no theorem said how far the hand moves the cue. Theorems for those were added.
  Items 124 and 125 put back make the proofs of T47 fail too.
  Of over 300 random mistakes since, the only ones that go unnoticed change nothing.
- **The new kernel against the game's code:** the same to the last bit in hundreds of thousands of whole shots and billions of single steps, but for
  the items it fixes.

Still to do: phase 5. The client has been played in a real browser (Edge), and every frame of 13 pots looked at: no ball was seen where none was. The
same check of the version before T47 found one in 5 of 8 games.

### Settled while the proofs were written

Where a rule left a number or a meaning open, the kernel has these. Each is easy to change.

- T33: a move that arrives up to 1 s after the clock ran out still counts. The player's own screen stops offering moves when its clock shows zero.
- T35: both tables have 10 s to confirm a start, or it is called off. If someone new takes over a seat in an unrated game that is still starting, their
  table must confirm too, and the 10 s start again.
- T33: the time for a move can be set from 5 to 99 s.
- T25: "the same two play again" means the next game at that table is between the same two.
- T43: a player booted while away sees the table as before until they are turned away.
- T45: a player invited to a table by two hosts, one after the other, who says no: both are told.
- T44: the game lays the cue to point at the ball that must be hit first in 9-ball, or else at the middle of the table; from the middle, exactly to
  the right. A ball can be picked up only while nothing is pulled and no hand holds anything, and the cue waits until the server has answered.
  A finger that moves under 8 px carries nothing. For a break the ball stops a hair short of the line. Space shoots only on a fresh press. When a
  touch is taken away, the aim and the mark go back to where it found them, and the pull goes to rest.
- T29: the hint is worked out again by the server and must be equal. A pull of 1/64 px or more always counts as a pull, and none never does.
- T25: the break's draw stays 1/64 px inside its range, so that rounding can't take the pull out of it. Today's can end 0.01 px outside.
- T7: the strike gives the faster of a ball's speed and roll (8.5 px a tick at the least), and 1.01 times its side spin. From then on only these
  raise it: two moving balls that meet, 1.22 times at most; the break's extra power, 1.36 times at each contact it acts on; item 115; and hairs for
  cushions and friction. That holds while it comes to 45 px a tick or less, as it does to the end of 97% of random shots. For the rest, the limit of
  64 px a tick each way is what is left.
- T13: the settle step moves a ball by half a pixel each way at most. The most seen is 0.023 px.
- T15 and T41: a contact that a guard stands in for is still told to the rules, but does nothing to the balls.
- T31: the frozen copy has two small additions, for what rounding leaves two balls, or a ball and a cushion, closing by after they have collided.
  The first acts in 1 contact of 4,850, by 0.003 px a tick at most. The second never did in 1.46 million bounces.
- T39: a tick is 15 ms, and the kernel says so. Whoever runs a table has to keep to it.
- T4 and T41: item 32's second half and item 114, found by the proofs. Together they change about 0.3% of random shots, nearly all by one gentle
  touch more or less.

**To agree with you:** T29 says that on a boosted shot the tip is sent "pulled back further along it". It is sent just as shown, and the server and
every table make it 1.4 times longer themselves, by the same code. Only the wording would change.

## Theorems

The numbers after a rule are the bugs that broke it when it was written, from the list under "What has to change first". All of those are
fixed, and the proofs hold for the game as it is now; "Where it stands" says which parts are tested instead of proved. Where a rule says "today",
it means the game as it was then: cue spin, the break's boost and the table were frozen as they were.

### Balls in motion

For every legal table, every strike the server accepts, and every tick:

| # | Guarantee |
|---|---|
| T1 | **Every tick ends.** Every loop has a proved upper bound. (Fixed: 2.) |
| T2 | **No arithmetic accident.** No overflow, division by zero, or index out of range. (Fixed: 4, 8.) |
| T3 | **Balls stay on the table.** Each ball is inside the cushions (within a fixed allowance for rounding), in a pocket's mouth, or pocketed. (Fixed: 3, 35, 50.) |
| T4 | **Balls on the table don't overlap** by more than a fixed allowance (target: 1 px, the fuzzer's limit today). (Fixed: 1, 3, 43.) |
| T5 | **Nothing passes through anything.** No ball's path within a step crosses a cushion beyond T3's allowance, or another ball beyond T4's allowance. (Fixed: 3, 35, 50.) |
| T6 | **No teleports.** A ball on the table moves no further than its speed allows, plus a fixed rounding allowance. (Fixed: 1, 43.) |
| T7 | **Speed is bounded** by the strike, counting the extra that the spin and sliding formulas and the break's boost give on purpose. |
| T8 | **Every shot stops** within a stated number of seconds. (Fixed: 8.) |
| T9 | **Same input, same result.** The engine is a pure integer function: no floats, clock, randomness or hidden state. (Fixed: 1, 74.) |
| T10 | **Pockets are exact.** A ball drops into a pocket if and only if its path comes within that pocket's capture distance, and it drops there and then. After that it touches no ball on the table until it is put back, and before the next rack only these ever are: the cue ball and the 9 after a foul, and in training a ball the player moves. No ball is lost, duplicated or renumbered. (Fixed: 41, 51.) |
| T11 | **Bounces are accurate.** The direction and speed of two balls after they meet are within a stated error of today's formulas worked out exactly. A bounce off a cushion matches a frozen copy of today's, bit for bit: its lookup tables turn it by up to 1.4° on a straight cushion, to either side alike. |
| T12 | **Contacts add no energy**, except through the spin model and the opening-break boost, plus a fixed rounding allowance. |
| T13 | **Rest is rest.** Ticking a table at rest changes nothing on it, and a ball on it that is neither moving nor spinning starts moving only when it is struck or another ball touches it, as T41 counts touches (the settle step may push balls that overlap apart, by a fixed allowance, before the stop is reported). (Fixed: 1, 47.) |
| T29 | **The strike does what was aimed.** The cue tip sent is exactly the one behind the line on the shooter's screen (on a boosted shot, pulled back further along it, as T31 says), so the ball follows that line. The strike names the first ball that the struck ball, keeping to that line, would touch before a cushion or a jaw (all as T41 counts touches), whenever there is one. The spin sent is where the mark is from the centre on their screen, halved and cut to whole steps, exactly as today. The ball leaves directly away from the tip, at the speed and with the spin the strike formulas give (with the pull as T25 varies it), within a stated error. Nothing else on the table changes. (Fixed: 1, 39, 45, 66, 75, 90, 92.) |
| T41 | **Every contact counts.** When a ball comes to touch another ball or a cushion, they collide there and then, in the order the contacts happen. None is missed and none is made up (a miss by less than the stated error counts as a touch, but only if the two were getting closer, so a ball that starts by parting from another, or moves along a cushion, doesn't touch it; and one that moves along a cushion's line, within that error, passes the tip of any jaw that ends on that line without touching it, sliding or rolling), and one touch is one collision: the same two don't collide again until they part or something pushes them together: another ball, a cushion, the cue, the break's boost, or their own spin, roll or friction. Place and time are within a stated error, and the aimer's hint never moves a contact by more than that. It has no other effect, except to say whether the break's boost acts (T31). A guard (see Design) may stand in for a contact only where three or more balls and cushions meet in one step, and only if taking those contacts in order would still break T3 to T6. A contact it stands in for is still reported (T15). (Fixed: 1, 4, 32, 35, 50, 89.) |
| T30 | **Between contacts, only friction acts.** Each ball covers the distance its speed gives. A rolling one keeps to a straight line and slows by the friction formula; a sliding one changes only as T31's formulas say. Within a stated error of them. (Fixed: 1.) |
| T31 | **Cue spin and the break's boost are exactly today's.** What spin does at the strike, at each contact and through friction, whether a ball slides or rolls after the strike and after each contact, when the boost acts (which depends on the ball the hint names) and how much it adds, the 1.4 times longer pull included, match a frozen copy of today's formulas, bit for bit (T25 varies the pull; the boost then makes it 1.4 times longer). Today's include item 42's fix. |
| T39 | **The table is today's table.** Cushions, pockets, capture distance, rack spots, the line, ball size, friction, the lookup tables, the length of a tick, the controls' limits and every other constant the rules rely on are exactly today's. |

**Cue spin and the break's boost are frozen** (T31): both are design choices. The only change to
either is item 42, agreed for balls that would have slid for ever. T7 and T8 have to hold with them as they are, and T11 does
not judge them against real physics.

### Between shots

These carry the guarantees above from one shot to a whole game.

| # | Guarantee | Bugs fixed |
|---|---|---|
| T14 | **Legal in, legal out.** The rack, every placed ball, every re-spotted ball and the end of every shot is a legal table: every ball at rest, neither moving nor spinning, and either potted or on the table, none overlapping by more than T4's allowance, and a placed or re-spotted ball not at all. T3 to T8 hold from any such table. A re-spotted ball goes on its own spot, or the next free place today's search finds, kept on the table (item 6). After a foul that doesn't end the game, the cue ball goes back to its spot if it was potted, or if a break left every other ball where it was racked; otherwise it stays where it lies. Judging a shot moves no other ball on the table. | 6 |
| T15 | **Reports are true.** The first ball hit, "a cushion was hit" (a jaw counts as one) and the pocketed list are exactly what happened. Fouls are judged on these. | 4, 7, 91 |
| T16 | **Every table agrees.** After every shot, and every move accepted or refused, once the server's messages arrive every player and watcher has the same game as the server, whenever they joined: balls, turn, groups, fouls, ball in hand, called pocket, the ball that must be hit first in 9-ball, whether it is running, who won, what it is waiting for, the time left (within a stated error), any open request to cancel, any right T34 gives, and whose seat is being kept. Only a shot still being played out on a screen may hold that up there, and with it the next cue and what T45 has it offer, for no more than a stated time after that shot's result, or whatever ended it early, arrived (the late-shot limit). While a shot is being lined up they also show the shooter's cue (which ball it is on, its aim and its pull) and spin mark, as these now stand on the shooter's own screen, within a stated delay. They also agree on the table around it: who is there, who sits where, who has pressed start, the host and the privacy. The server passes on every strike, move and result it accepts, and answers every one it refuses, within a stated delay (if balls are moving, the answer comes when they stop), and every table that was there for the strike, and has stayed connected and awake, plays the shot out just as the server does, unless that would pass the late-shot limit. Applying the server's result to a table that played the same shot changes nothing. | 8, 12, 15, 16, 17, 29, 36, 37, 52, 53, 57, 74, 94, 100, 101 |
| T17 | **The rail is orderly.** Every pocketed ball reaches it within a fixed time, one at a time and in the same order on every table, with no two overlapping, whenever a player joined. When one leaves the rail, those behind it close up. | 36 |
| T47 | **A ball is drawn where it is, and nowhere else.** Once a table's first game has begun, everyone there sees every ball of the game, whenever they came: one on the table where it lies, and a potted one where it lies on the rail. One that has dropped is gone from the screen at once, and isn't seen again until it rolls along the rail. With smooth motion on, a ball may be drawn part of the way that the last tick took it, along the table or along the rail, always forwards. It is never drawn between a pocket and the rail, between the rail and the table, or on its way to where a player or the server has put it. Two exceptions: a ball that a player holds is drawn under their hand (T44), and small windows leave out the potted ones (T45). | 124, 125 |
| T32 | **A move does exactly what it says.** It is accepted if and only if the player sent it during that same turn and these rules allow it at that moment. A placed ball goes exactly where it was put, the pocket or group is the one sent, and nothing else changes except as these rules say: choosing a group after a foul passes the turn, the choice made starts a full clock for the shot (T33), and the rail closes up behind a ball taken off it. A refused move changes nothing, on any table, once the server's answer has arrived. | 8, 10, 15, 65 |

### Turns and scoring

| # | Guarantee | Bugs fixed |
|---|---|---|
| T18 | **One shot at a time.** The game moves only through waiting for both tables to confirm the start (T35), aiming, moving, choosing a group and over. Shots, placements and called pockets are taken only while a running game is aiming, a group only while one is being chosen. Each strike is judged exactly once, when every ball has stopped moving and spinning, unless the game ends or a training player re-racks first. Until then no command changes the balls, the turn or the score except a training re-rack, a resignation or a cancel both players agree to. | 8, 10 |
| T19 | **Only the shooter acts, and only legally.** The ball struck is the cue ball (in training, any ball still on the table), with no more power or spin than the game's controls give for that shot. A break is a shot taken while every other ball is exactly where it was racked (T31 says when the extra power acts, which is not the same). The ball a strike names as its first contact, if any, is the one T29 says, within a stated tolerance. A called pocket is one of the six, a group is solids or stripes, and only the cue ball is placed, only with ball in hand, on a free spot: behind the line for a break, anywhere on the table otherwise. T38 says what training allows instead. | 3, 8 |
| T20 | **A foul always passes the turn**, with ball in hand, unless it ends the game. The start of a game and a time-out are the only other ways to get it, and it lasts one shot. Without a foul, the shooter goes on if and only if they potted a ball that counts: one of their group, or any ball on an open table or in 9-ball. | 9, 13 |
| T21 | **Groups are fixed.** Only a pot on an open table sets them. Both kinds potted: the shooter chooses, even on the break. One kind: the shooter gets it, except on the break or after hitting the 8 first, which leave the table open. They are always opposite, and never change until the next rack. | 8 |
| T22 | **8-ball ends correctly.** Only potting the 8, a resignation, a forfeit, a cancel or the table closing ends it. The shooter wins if and only if their group was already cleared (or only the 8 was left, groups or not), the 8 was hit first, it went in the called pocket, and the cue ball stayed up; any other way of potting it loses. A pocket is called only while aiming, and only when the 8 is the right ball (T26), and the call holds for that one shot; without one it is the top middle pocket. | 30 |
| T23 | **9-ball ends correctly.** The lowest ball must be hit first, potting the 9 without a foul wins, a player's third foul in a row loses, and their next legal shot clears their count. A 9 potted on a foul goes back on the table, unless the foul ends the game. Nothing else ends it but a resignation, a forfeit, a cancel or the table closing. | none |
| T24 | **One winner.** A finished game has exactly one winner, and no screen reports it twice. Whoever resigns or is forfeited loses; a cancelled game has no winner. | 16 |
| T25 | **The start is fair.** Every game starts from the right rack (8 in the middle; or 1 in front and 9 in the middle), with the cue ball on its spot, the same one on every table, with ball in hand, no groups and no fouls carried over. In 9-ball the other balls are shuffled for each game, evenly at random. Each of the nine, the 1 and the 9 too, starts up to 0.1 px right of its spot and up to 0.1 px below it, by two draws of its own, made afresh and evenly at random for each game, so no break does the same thing every time. For each game (in training, each rack) the server also draws how the break's power varies: the pull, before any boost, ends up within 10 px of what it was, but never under 1 px (unless it was) or past full power, with every pull in that range equally likely, in steps too fine to repeat. So a full break loses up to 10 of its 120. That acts alike on every table, on every break (T19), whatever ball it names, and on any other shot T31's boost acts on. Outside training the balls are racked only at the start of a game. The first turn is drawn evenly at random too. The server makes all these draws as the game starts, each without regard to the others or to who is playing, and outside training nobody can know any of them, except what carries over from their last game, until both tables have confirmed the start (T35). If the same two play again at that table, the first turn goes to the player who didn't have it last time, however that game went (what counts is who last sat in each seat before it ended); but after a game of theirs that was cancelled before anyone struck, it stays with the same player, and so do the rack and the break's draw. | 20, 24, 93 |
| T26 | **Fouls are exact.** 8-ball: no ball hit, the wrong ball hit first, or the cue ball potted. 9-ball: those, or no cushion hit and nothing potted. The right ball is any but the 8 on an open table, then one of your group, then the 8 once they are gone (or once only the 8 is left, groups or not); in 9-ball, the lowest. It is judged on the table as it was before the shot, and a shot is at most one foul, however many ways it breaks these. | 13, 30 |
| T27 | **Both seats are treated alike.** Swap the players and the same shot gives the same outcome, swapped. | none |
| T28 | **No dead ends.** Outside training, from every state a game can reach, legal moves lead on to an end someone can win, and T45 says they are offered. Once their table has confirmed the start, nobody seated in a rated game resigns or leaves it by choice, however they do it, without being asked first, as far as their browser or phone lets the game ask. On a timed table the clock covers every wait for a player, connected or not. | 14, 17, 23, 30, 44 |
| T38 | **Training stays simple.** One player, whose turn it always is, with no fouls, groups, clock or winner. It starts when they press start and ends only when they resign or the table closes; if they leave while others watch, whoever sits down next carries on. Once it has started they may strike any ball on the table, move any ball to any free spot whenever nothing is moving, and re-rack at any time (after which they can strike once the new rack has reached their screen). It starts from, and re-racks to, T25's rack (in 9-ball, shuffled when it starts and kept in that order at each re-rack, with every ball exactly on its spot), each time with a new draw for the break's power; otherwise T20 to T27 and T33 to T36 don't apply. | 8, 15, 48, 49 |

### Around the game

Sitting, starting, leaving and the clock can end or change a game too, so they need rules of their own.

| # | Guarantee | Bugs fixed |
|---|---|---|
| T33 | **The clock is fair.** The server keeps it. Every shot, and every choice of group, gets the full time, counted from when it became theirs to make: the table's setting (five to 99 seconds, as today's box for it takes), or three minutes for a shot with ball in hand and for everything on an untimed table. On a timed table the turn passes, with ball in hand, exactly when that runs out, never early or late, whoever is connected (unless T34 ends the game), and never once the shot has been accepted. A shot or choice sent before the player's own screen shows zero is never too late, on any connection within a stated delay: their screen runs out that much early. On an untimed table it never passes for that; T34 says what the other player can do instead. | 8, 14, 17 |
| T34 | **A game ends early only by right.** Players resign only for themselves. When a player has kept the other waiting for three minutes, plus the delay T33 allows (so a move sent in time still counts), by not moving on an untimed table or by being away on a timed one, the other can cancel alone, or forfeit them if the table allows it, but do neither while balls are moving. Only time the waiting player has spent in their own seat counts, so one who was away, or has just taken over the seat, waits the rest of it first. A resignation, a forfeit, a cancel alone or a yes to a request to cancel ends the game there and then. The three minutes start again when the player they are counted against strikes or chooses a group or, on a timed table, comes back. While the waiting player is in their seat and no balls are moving, the right stays on offer on their screen until the player it is over next strikes or chooses a group or, on a timed table, comes back, someone new takes that seat, or the game ends. Any other cancel by the players takes both. A player can have only one request open, and once their opponent has refused can ask again only after another shot has been struck or a new game has started. A request lapses when it is refused (and the asker is told), a shot is struck or judged, a turn's time runs out, a seat changes hands, or the game ends. If both players have left a rated game, it waits three minutes for either to come back, then is cancelled. However it ends, it stops on every table, the server's included, and a player who had asked to cancel so that they could leave, and whose request was agreed to or still open, leaves then, but nobody else has to. | 10, 16, 21, 26, 27, 49, 60, 83 |
| T35 | **A game starts only by consent.** It starts as soon as, and only when, no game is running, both seats are taken by two different players, and both have pressed start since the last game ended or a seat changed, whichever is later (in an unrated game, one of them is enough). A press counts only against the opponent it was made against, and lapses after three minutes. Nobody can strike, and no clock runs, until both players' tables have confirmed the start, which each does by itself as soon as the start reaches it. From the last press until then, both are shown that the game is starting, as soon as T45 says news reaches them. If a player stands up or leaves before their table has, is booted before both have, or a table doesn't within a stated delay, the game is cancelled, with no winner. | 10, 18, 28, 38 |
| T43 | **Seats are open and fair.** A table opens when its maker asks, if the room has one free, public, with the settings they picked and them as host. Play Now takes a player to the lowest-numbered table they may watch or play at and aren't at already, or opens a rated 8-ball one, with today's other settings, if there is none. A table closes and forgets everything as soon as nobody is there and T34 isn't keeping a game. Its settings (game, rated, timer, forfeits, and its maker's description if they wrote one) never change, and everyone can see them all before they sit. Public: anyone can watch or take a free seat. Protected: anyone can watch, only the host and the invited can sit. Private: only they can do either. A change of privacy removes nobody already there. A player holds at most one seat at a table. The host can invite any other player. The invitation is shown to them once, and they can accept it, which brings them to the table, or decline it. It goes when they answer it, come to the table, are booted while there, or leave the room, or when the table closes. If they decline, whoever invited them is told, with any reason they gave, if still in the room. Whatever they answer, they count as invited from the moment they were invited until they are booted or the table closes, and so, from then on, does anyone who has hosted or sat there. But if they aren't in the room, or on the screen they are using there have turned invitations off or ignore the host, the host is told that it didn't reach them, and nothing else changes. T36 comes before all of this. Standing up or leaving frees a seat, except where T36 keeps it. Only the host invites, boots or sets the privacy, and they can't boot themselves; if they leave, whoever has been there longest takes over, or if nobody is there, the first to come in. A boot bars a player from that table until they are invited again; if they are there, it takes them off at once, tells them and empties their seat, and if they aren't, they notice nothing until they try to come in. Losing the connection counts as leaving, in every rule, within a stated delay, and a connection that takes nothing in for a stated time counts as lost. Being quiet does not, however long. Once a player has logged in, the game never cuts their working connection itself, unless they log in to the same room again, are banned, break a flood limit or send something it can't read, or the server stops; and a screen never logs in by itself once its player has logged in to that room on another screen since. Nobody, player or watcher, can be booted from a table while a rated game runs there, from the moment both tables have confirmed its start until it ends. | 25, 28, 29, 31, 55, 57, 58, 59, 61, 62, 68, 71, 76, 84, 85, 86, 87, 88, 102, 104, 106 |
| T36 | **In a rated game, a seat is its player's until the game ends.** Nobody else can play, or lose, in their name, and if they drop out they can always come back to it. A player has left while they aren't sitting in their seat, even if they are still at the table, and is back once they sit in it again. | 16, 21 |
| T37 | **Watching changes nothing.** A watcher joining, leaving or sending anything, short of taking a free seat, booting as the host or being the last to leave a table (T43), has no effect on the game. | 8, 16, 22 |
| T40 | **The result goes to the two who started.** It is recorded once for each of them, with their own ratings, wherever they are when the game ends. Only a finished rated game counts, and it changes the rating each has at that moment. | 22 |
| T44 | **The controls are the player's own.** While a shot is theirs to make, only the player's own hand moves their aim, pull, spin mark or a ball they hold, and a held ball moves only as far as the hand does. The hand moves them just as in today's controls, with items 46, 48, 79 and 80 fixed. The game lays the cue itself, at a stated place, only when a shot becomes theirs, when they sit down to one, and when the ball to strike is placed or changed or the balls are re-racked. Nothing is pulled and no ball is held then. The spin mark starts every shot, and every sitting down, in the centre. When a shot stops being theirs to make, or a touch is taken away, whatever they hold goes back, and no shot, placement or call comes of it. Their screen sends a move when, and only when, they make it, and as it was shown at that moment (a strike as T29 says). A click without a drag moves no ball. | 15, 45, 46, 48, 52, 79, 80, 100 |
| T45 | **Everyone is told, shown and offered it.** Every change to what T16 lists reaches everyone at the table within a stated delay, anyone whose own connection is lost, player or watcher, is told within a stated delay and offered the way back, and everyone in the room sees who is in it, the tables open now, with their settings, seats, who is there and privacy, and the players' ratings (or that one is still provisional) and records. Each player's screen also knows which tables they count as invited to, even if they just came back (a boot while they were away stays hidden, as T43 says). A screen shows all that T16 lists, except what today's leaves out: 9-ball's count of fouls and the clock at an untimed table; with small windows on, the potted balls and the status line; and, on a phone or tablet, which shows one window at a time, the room and any other table, and while it shows the game alone, who is there, who sits where, the host and the privacy, all of which its menu brings up. Everyone, in training too, is offered all that these rules allow them, and nothing they would refuse, by the latest news their screen has had, even if they just came back: opening a table, answering an invitation, sitting, watching, standing up and leaving (for someone seated in a running rated game, only as today's question does: forfeit, ask to cancel, or stay), pressing start, their move, a re-rack, resigning, asking to cancel, answering that, T34's rights, and as host inviting, booting and the privacy. What they choose is sent there and then and, where these rules allow it, does just what they chose, and only at the table, seat, game or request, and to the player, it was made for. The server acts on all that reaches it in the order it arrives, within a stated delay, and tells the sender of anything it refuses (for a move, as T16 says). No message ever tells anyone of something that didn't happen, such as an invitation, a boot, a decline, a refusal or a result, or promises what these rules don't allow. When a game ends, everyone there is told who won, or that nobody did, and so is a player whose seat was being kept (T36), or who counted as there but lost their connection before the news reached them: as soon as of any other change if they are in the room, or else as they next come into it. | 16, 23, 25, 27, 29, 31, 44, 48, 49, 55, 56, 57, 58, 60, 61, 62, 63, 67, 68, 69, 70, 72, 77, 81, 82, 85, 86, 88, 95, 96, 99, 101, 102, 103, 104, 107, 108, 109, 110, 111, 112, 113 |
| T46 | **Each table stands alone.** Every rule speaks of one table in one room, and of the game being played there, unless it says otherwise. Nothing that happens at one table changes anything at another, except the players' ratings (T40), and any message about a table shows which one it is. When a rule gives a screen a time to show, tell or do something, the time its page sleeps, or its own connection adds (for the cue and spin mark, the shooter's page and connection too), comes on top, and no more. The times the server keeps, such as T33's clock, T34's three minutes and T35's wait for both tables to confirm, never stretch for that, and nor does the time to tell a player, once their page is awake, that their connection is lost. | 58, 70, 71, 86, 97 |
| T42 | **Nothing else happens.** A game and its table change only when one of these rules says so, and only in the way it says. So the turns, the scoring and everything around the game are proved equal to a reference written from this list, not just checked against it rule by rule. | 8, 10, 15, 16, 105 |

### Not covered, on purpose

- How real the spin and the break's boost feel, and which of two contacts at exactly the same instant is resolved first (ball order decides, the
  same on every table).
- House rules the game already has, which stay:
  - 8-ball has no cushion rule, and potting the 8 on the break loses.
  - An open-table pot sets the groups even on a foul (but not after hitting the 8 first, T21).
  - At an untimed table without forfeits, a player who leaves can only be cancelled on, so leaving avoids the loss. That is what the setting
    means, and T43 makes sure both know it.
  - A time-out doesn't count towards 9-ball's three fouls, and any cushion hit counts, even one before the first contact.
  - The break's boost, for as long as it lasts and whenever it acts (items 19 and 34).
  - In an unrated game the host may boot a player, and anyone T43 lets sit may take over an empty seat. Someone new takes on its group and
    fouls, with a full clock, and any right to cancel or forfeit over the player before them ends. A player who sits back down in
    their own seat gets no fresh clock, and T34 says whether the right ends.
  - Logging in to the same room again closes your old connection without asking. That counts as leaving, and you can sit down again (T36).
  - A host who drops out, even for a few seconds, isn't host again when they come back, unless nobody else was there. So in an unrated
    game the new host can boot them.
- Drawing, sound, chat and the ratings formula. They use the game's result but can't change it.
- Bans and flood limits. They can keep a player out, even in the middle of a game.
- The original's page switches, which can only be set in the address: kids' mode (`category=kids`), which hides inviting, booting, the privacy,
  chat and the list of players; `isladder`, which leaves out Private; and `yahoo.games.nopopuptables`, which shows a table in place of the room.
- Accounts and passwords. In these rules a player is whoever signed in under that name; how signing in proves who they are has its own
  tests.
- Saving a game, and tables that play by themselves (`automat`). The game offers neither. So when the server stops, its tables are gone,
  the games still running count for nobody, and news that hasn't reached someone yet is lost. Results already recorded stay.

## What has to change first

(All fixed since, but for those named under "Where it stands". They are kept as they were written, with the names the code had then.)

Found by reading the code or running it. 14, 31, 60, 61, 62, 85 and 111 were only read. The rest were reproduced, at least in part, against the
built code: the physics and the scoring mostly against `YPool.Common.dll`, the others with a real server and clients in one process, or in the
real windows. 19, 34 and 78 are not bugs, and 98 is a list of documents. The rates in 32, the later ones in 7 but the last, and those marked
so elsewhere, are from a second check.

1. **The aimer's hint can teleport the cue ball.** `PoolBall.ResolveBallCollision` moves the ball to the client's first-contact point whenever
    it hits the hinted ball, even if that point was nowhere near its path. A made-up hint moved it 139 px in one tick. The fuzzer passes no
    hint on any shot, so it could not see this. Fix: the hint moves no ball, makes no contact and steers nothing. It only says whether the
    break's boost acts (T31, T41). A made-up hint can also strike a ball from afar: with the hint naming ball 1, the cue ball sent it off at 10
    px a tick from more than 200 px away. Same fix. And while the ball rolls, `RollStep` turns it towards the hinted point every tick. On an
    empty table a made-up hint turned a straight shot by 126° and stopped the ball on the point. Same fix. Even within today's tolerance of 2
    px, hints turned a 30° cut into anything from 24° to 37°, and turned a shot that passes 1.5 px clear into a hit. Same fix. An honest hint
    also outlives its shot. In training, a cue ball that stopped short of the hinted ball jumped up to 207 px in one tick when that ball was
    then struck into it. Fix: forget the hint when the shot ends. In ordinary play too, about 1 in 2,000 soft shots stop short, then jump to
    the hinted ball, by up to 403 px, and count as a hit. That is item 4 and the hint together, and item 39 doesn't cure it. Both must be
    fixed. Nor is an honest hint always right. If the cue ball touches another ball at the start, `PoolTableClient.ResolveCollisionHint` names
    that one instead of the one aimed at, and the cue ball was thrown 23 px (7 of 312,000 shots). A cue ball that narrowly missed the hinted
    ball also turned round in the open and went back to it (about 1 in 7,000; never with item 39's exact tip). Fix: name the ball the aimer
    found. The aimer must then count a ball the cue ball already touches: today it skips it and finds the one behind, and an honest strike
    would break T19. Fix item 39 first: the steering hides it today. The hint's code also works in floats (T9). Fix: integers.
2. **`PoolEngine.ShiftFromIntersect` can loop for ever.** It pushes a ball towards the table's centre; a ball exactly at
   the centre has no direction and never moves. Reproduced by calling it directly; not shown to be reachable in play.
   Fix: push such a ball in a fixed direction.
3. **The server does not check strikes.** `PoolTable.Handle` passes the client's numbers straight in. Speeds of 583 px a tick were accepted (a
    full-power break is about 33), and 11 of 3,000 such shots overlapped balls by more than 1 px. No theorem can hold without limits on the
    input. Fix: refuse them. The limit on the pull must leave the break's boost alone: it multiplies the distance from the ball's centre by
    1.4, so a full pull of 120 becomes 172. Both limits need a small margin for rounding: a recorded shot has a pull of 120.74. A changed
    client can also claim the boost by naming a ball of the rack while aiming elsewhere (read in the code). Fix, after item 39: refuse a strike
    that names any ball but the one T29 says, within T19's tolerance (measure how far off an honest aimer's ever is, and allow no more). Naming
    a rack ball behind a loose one got the boost too: 32.6 px a tick instead of 22.7.
4. **A ball that has almost stopped can "hit" one across the table.** `PoolBall.TimeToBall` gets a time too long for the number it is
   stored in. It wraps round to below zero, which counts as touching now. Nothing visibly moves, but the shot is judged as a hit. Of
   about 4,780 shots at 15 to 100% power that touched no ball, 42 were reported as hitting one, up to 375 px away, so a foul was
   missed or the wrong one called. Very soft opening shots did it 215 times in 9,000. The same function also overflows 64 bits for
   balls about 460 px apart closing at 50 px a tick, which the README argues is harmless (not reproduced). Fix for both: skip pairs
   too far apart to meet this tick. `LineSegment.Intersect` wraps in the same way on nearly parallel lines. It was never taken for a hit in
   50,000 shots (second check). Same fix.
5. **The opening-break boost can multiply speed on each collision**, so T7 and T8 don't follow from energy loss alone. With the boost, some
    ball went faster than the strike in 63% of 368,025 breaks, by up to 8% (run). T7 allows that, but the bound has to be worked out with the
    boost in it. The boost can also leave two balls closing after they have hit each other (14 of 1,465,926 breaks), and they then collide
    again. Pairs with made-up speeds overlapped by 1.39 px that way, over T4's 1 px. No real shot came near it (0.15 px at most), but that is
    evidence, not proof.
6. **A re-spotted ball can land off the table.** `PoolEngine.PlaceAvoidingOverlap` searches down the table, then starts the next column at y
    11, above the top cushion (y 45). Two balls below the spot are enough: the cue ball went to (149, 11), and in 9-ball the 9 went to (426,
    11), where nobody can hit it. Fix: search only the play area, starting each new column at y 46, just clear of the cushion.
7. **The wrong ball can be reported as hit first.** `IteratePlayArea` reports each contact it considers, not the one that happens first. In 217
    of 200,000 random shots the report named the wrong ball, and in 1 it named a ball when it had resolved no contact (those of item 4 come on
    top). That can turn a legal shot into a foul, or hide one. After a break, with shots aimed at a ball, it is far commoner: at least 169 of
    32,500. "A cushion was hit" is reported the same way, and was wrong in 4 of 360,000 shots. Fix: report contacts when they are resolved.
    `PoolBall.PutBackInsideCushion` also bounces a ball off a cushion without reporting it (read in the code). Same fix. On 9-ball breaks the
    wrong ball was named in 3.6% of 250,406 (run).
8. **The server accepts moves it should refuse.** From `PoolTable.Handle`: any client at the table can send a time-out at any moment, which
    stops moving balls and passes the turn; a shooter can strike any ball, such as the 8; and a group or called pocket can be any number. In
    training a potted ball can be struck, and that shot never stops (the player's own keys can do it, if the ball they just struck dropped);
    and a time-out gives the turn to a second seat that doesn't exist, which leaves the table stuck. Fix: check who sent it, the phase and the
    value (item 17 then takes no time-outs from clients at all). The check must come before anything is stored: a strike's numbers are kept
    first and its sender looked at after, so one message from a watcher turned the server's rolling cue ball by 92°, while the shooter's own
    table played on straight. The same goes for the cue and the spin mark: a watcher's are kept too, and sent to a shooter who comes back (read
    in the code). The ball must also keep its own copy of the hint: today it shares the server's. Outside training the client already limits
    which ball its player can strike, and when it sends a time-out, so normal play is unaffected. Two values can upset other people's screens.
    A changed client can set a table's privacy to -1 (run), or an all-star account can pick a picture that doesn't exist (read), and each
    screen that hears of it then fails while handling the message (read). Same fix. A new table's settings aren't checked (`Room.DoMakeTable`;
    both run). With a timer of 2,147,484 s or more the breaker loses the turn at once, and at a rated practice table resigning closes the
    player's connection. The second needs a changed client, but a phone's keyboard gets past the timer box's two digits (`YahooNumericTextBox`;
    run with a stand-in for that keyboard). Fix: refuse settings the game doesn't offer, and hold the box to two digits however they are typed.
9. **One foul keeps the turn.** In 8-ball with groups still open, potting a solid, a stripe and the cue ball together lets
   the shooter choose a group and shoot again with ball in hand. Fix: they still choose, then the turn passes.
10. **A finished game still accepts a shot.** `PoolGame.DoStrike` checks the turn and the phase but not whether the game is running. After
    a resignation while aiming, a strike was accepted and the ball moved. Fix: refuse it.
    Resigning mid-shot also leaves the balls rolling. Fix: stop those on the table (a potted ball still has to reach its place on the
    rail, and `PoolEngine.Stop` halts it halfway), and send where the server stopped them, or each table stops them somewhere else. The
    same goes for a cancel. The shot must not be judged either: after a resignation mid-shot the turn still passed, the cue ball was put
    back on its spot, or the group question was asked.
    A game that hasn't started accepts one too: the cue ball moved 224 px. The same check fixes it. A finished game also takes a group and
    a called pocket. Fix: refuse every move unless a game is running.
11. **Fixed: each table judged the 9-ball break by its own shuffle.** The balls' places were sent, but `NineBallSetup` judged "is this the
    break?" against a rack the client had shuffled itself, so a client never saw a 9-ball break as one. After a break that missed the
    rack, the server put the cue ball back on its spot and the client left it at (300, 80). It also let a 9-ball breaker put the cue ball
    past the line, which the server refused, and the tables were still 31 px apart after the shot. Every table now goes by the places it
    was sent (`docs/divergences.md` row 66).
12. **Joining mid-shot can leave a player with a different game.** The saved state leaves out whether the shot is the break and
    which ball must be hit first. A joiner during an 8-ball break saw groups assigned that weren't; one during a 9-ball shot
    saw a foul and the wrong player's turn. Fix: send both. This changes the protocol, so server and clients update together.
    A joiner's 9-ball foul counts are sent, then reset to 0 by `PoolGame.Read`. At a third foul the server's game ended and the
    joiner's went on. Fix: reset before reading. No protocol change.
13. **One foul in 8-ball is missed.** Hitting the 8 first while a ball of your own is left is a foul, but if that last ball
    drops on the same shot it isn't called: the turn passes without ball in hand. Fix: judge on the table before the shot.
14. **Choosing a group has no time limit.** The client sends a time-out only while aiming, so on a timed table a player can hold
    the game there. Read in the code, not run. Fix: let the clock cover it; running out passes the turn, groups still open.
    The question must then close on their screen, and the clock show while they choose.
15. **A refused strike splits the tables.** If time runs out just as the shooter strikes, the server takes the time-out and refuses the
    strike, but the shooter's own table has already played it. The balls were 75 px apart, and stay so until the next shot ends. Fix:
    every time-out also carries the table, and the server answers a refused move with the current table, or, if balls are moving, once
    they have stopped: the table's message has no speeds in it, so a table sent in the middle of a shot stood still until the result.
    `PoolEngine.Initialize` must first empty its lists of balls: a table that is sent the game a second time would list every ball twice,
    and `PoolArea.InitializeBalls` draws them twice. The time-out needs the table too: when a strike was held up until after the
    opponent's next shot, the late player's screen showed that shot from the wrong places, up to 465 px apart (run in the game's own
    code). The cue also keeps hold of the old table's ball: a pull of 30 px was then sent from 205 px back (`CueSprite.SelectedBall`). The
    player's own aim, pull, spin mark and held ball must survive it too. Today it clears the pull and the mark and puts the held ball
    back, and the next cue message, even their own coming back, overwrites the aim. In training, a strike sent just after a re-rack isn't
    refused: the server plays it on the new rack, while the player's table racks again and ignores the result. Fix: the player can't
    strike until the re-rack has come back.
16. **Anyone at the table can end the game.** `Table.DoResign` doesn't look at who sent it. A watcher resigned for a player and the rated loss
    counted; so did a player resigning their opponent, still seated, at a table that forbids it. One player alone can also "accept" a cancel
    nobody asked for: both players' games stop, the server's doesn't, and no new game can start there. A real request never lapses either: it
    could still be accepted two shots later. Fix: check the sender and the reason, drop old requests, close the question still open on the
    other player's screen, tell the asker when it is refused (`Table.DoCancelResponse` drops that), and not only in the chat, which a phone or
    tablet hides, show an open request to everyone who comes in or comes back, and stop the server's game too. Nothing limits asking again
    either: 72 requests, each refused at once, reached the shooter in 15 s of one turn (run). Fix: T34's limit. An old answer counts too: a yes
    that arrived late ended the game after a newer request (run). Fix: the answer says which request it is for. A watcher pressing start wipes
    the start marks from every screen while the server keeps them, so the next press started a rated game with no mark showing. It takes a
    changed client. Same fix. Forfeiting for someone else needs no changed client: a watcher who typed `/force forfeit` in the ordinary client
    ended a rated game, and 20 points moved (`TableControlContainer.ParseCommand`; run). Fix: check the sender, as above.
17. **The clock lives in the shooter's client.** The server has none. When the shooter left a timed game, the turn had not passed
    after 400 s; a changed client can also never time out. Fix: the server keeps the time, allows for
    the delay on the way (T33), takes no time-outs from clients (their screens reach zero early) and tells every table, joiners included:
    a player who came back to a timed game had no clock running.
18. **"Ready" outlives the player.** Alice pressed start and stood up, Carol sat down, Bob pressed start, and a rated game began that
    Carol never agreed to. The other way round too: Alice agreed to play Bob, and it started against Carol. Fix: clear both when
    a seat changes, and send with the press who it is against.
    A press never goes stale either: Bob could press, walk off, and lose a rated game that started ten minutes later (read in the code).
    Fix: it lapses after three minutes.
19. **Not a bug: a design choice.** The break's extra power goes by its own test (six balls in the rack and a packed target), so a second
    shot into a pack that barely moved gets it again.
20. **The first breaker isn't drawn.** `PoolGame.Setup` always sets the same random seed, so seat 1 (the second seat) broke first at 200 of 200
    new tables. Fix: the server draws as the game starts, and sends the result once both tables have confirmed (item 38). The seed is sent to
    everyone at the table beforehand, so a random one would still give it away. The break also goes by seat, so changing seats between games
    gets you the break twice. Fix: go by player. `PoolGame.ConfigureStart` also passes the break on after a game cancelled before anyone
    struck. Fix: as T25 says.
21. **Someone else can lose your rated game.** Bob left, Carol took his seat and resigned, and Bob lost 20 points. The host can
    also make the table private once an opponent drops out: Bob couldn't get back in, and Alice forfeited him. Fix: in a rated
    game that seat is kept for the player who left, whatever the table's privacy.
    If both leave, the game never ends either: two watchers sat down and one resigned, and it was Alice and Bob whose ratings
    changed. With nobody watching, the table closes at once and the game vanishes. Fix: keep the game for
    three minutes, then cancel it. `Table.LeaveId` must then clear the host as well, or the first to come in finds an absent one, and
    `Table.PruneStaleState`, which runs whenever anyone enters the room, must keep the table too.
    Everyone must be told that the seat is kept, and the client that it is theirs: on a private or protected table it greys out Sit and
    doesn't offer Watch.
22. **Closing the client escapes the loss.** A result is recorded only for players still in the room. The loser closed the client and was then
    forfeited: no loss was recorded, and the winner gained 0 points instead of 20. Fix: record both, by name, as a change to the rating each
    has when the game ends. A watcher joining while a player is away also wipes that player's name from the game's record. Fix: write it once,
    at the start. It goes wrong with the winner away too: they were in another room, nothing was recorded for them, and the loser lost 39
    points instead of 20, as the server took the winner's rating to be -32768, its mark for "none yet" (`Ratings.Provisional`; run). Same fix.
23. **Coming back while choosing a group.** The choice is offered only at the moment the shot ends. A player who dropped out and came
    back was never asked, and can't shoot either. Fix: offer it whenever the game is waiting for it.
24. **The 9-ball rack is never reshuffled at a table.** It is shuffled once, when the table opens: three games in a row had the balls in the
    same order. Fix: the server shuffles for each game, except where T25 keeps the rack (then item 54's hair and item 64's draw must stay as
    they were too). The message that carries it is already there: item 54 sends each game's places.
25. **An invited player can't sit.** At a protected table, joining uses up the invitation that sitting then needs. It worked only after a
    second invitation. Fix: keep it until they are booted or the table closes. Someone who has already played there is refused too, if the host
    protects the table once they stand up. Read in the code. Fix: count anyone who has hosted or sat there as invited, and tell their client
    so, or it greys out Sit. The same goes for an invited player who leaves the room and comes back. `TableList` also never offers Watch on a
    private table, even to someone invited. Nor does it offer them Join, there or at a protected table (run). Fix: offer both to them. Telling
    a client that its player counts as invited must not show the message that the host has invited them.
26. **Agreeing to a cancel throws you off the table.** Bob asked to quit and cancel, and Alice agreed: her client left the table and Bob
    stayed. The server sends the name of the player who agreed, and the client takes it for the one who asked. A player who cancels alone is
    thrown off for the same reason (read in the code). Fix: send who asked to quit, if anyone did, and say that the game was cancelled even
    when no name comes with it. They must also leave if the game ends another way while they wait, such as by a resignation (T34).
27. **The offer to forfeit shows only once.** On an untimed table the waiting player is asked when the three minutes run out. If they choose to
    wait, they are never asked again, and at an unrated table they are never asked at all. Fix: keep it on offer. At a table without forfeits
    nothing is offered at all, although the text says it will be, so if the opponent has gone the only way out is to resign. Read in the code.
    Fix: offer to cancel alone, and have the text promise only that. On a timed table nothing is offered when the opponent has gone, only when
    a clock runs out. Fix: offer it after three minutes away, counting only the time the other player was in their seat.
28. **A boot doesn't empty the seat.** The server only tells the player's client to leave. Bob pressed start as Alice booted him, and the rated
    game began, with an empty seat. A changed client can also ignore the boot, stay and sit down again: `Table.DoSit` doesn't look at who was
    booted (read in the code). Fix: the server empties the seat and takes the player off the table itself, and their client stops sending its
    own Leave.
29. **Newcomers don't know a table is protected, or who has pressed start.** The privacy is sent only when it changes. Carol entered the
    room afterwards, saw a public table, and pressing Sit did nothing. The start marks aren't sent to newcomers either, nor who won a game
    that has just ended. Fix: send all three with the table.
30. **An 8-ball game can become impossible to win.** Balls potted on the break, or after hitting the 8 first, leave the table open. If all
    fourteen go that way, hitting the 8 is always a foul, potting it always loses, and no pocket can be called. Very rare. Fix: when
    only the 8 is left, it is the right ball for both players.
31. **Nobody is told that forfeits are off.** The table's description lists the game, the timer and "rated", but not this. Read in
    the code. Fix: show it.
32. **A graze can stop a ball dead.** After the first touch, rounding can leave the two balls still touching and closing by a hair, so they
    collide again, dozens of times in one tick, and each time costs speed. A cue ball at 9.8 px a tick brushed a ball and stopped on the spot.
    About 1 in 20,000 ordinary shots, and 2 in 100 very thin ones at low speed. Fix: one touch, one collision, until something pushes them
    together again (T41). A ball with follow often does that by itself: 267 of 300,000 ordinary shots. For the proof: in T41 two balls have
    parted once they are moving apart. A hair between two that are still closing doesn't count, as T41 takes them to be touching. The proofs
    found more of it: the game rounds the test for "closing" down, so just after a touch the pair can seem to be closing still and touch
    again at once, up to 2.7 px a tick slower each time. 119 of 1,728,526 whole shots (run). Fix: test it exactly.
33. **Fixed: corner pockets had a dead strip.** The part of the table where pockets aren't looked for reached into the corner pockets'
    14 px, so a ball rolled gently at a corner stopped 12.4 px from its centre and stayed up (`docs/divergences.md` row 63).
34. **Not a bug: a design choice.** The break's boost lasts the whole shot, so a slow ball near the back of the rack can still get it seconds
    after the break.
35. **Balls can cut a pocket's corner.** Out of a pocket's mouth, a ball can pass the very tip of a cushion without bouncing, by up to 2.1 px:
    127 of 6,866 made-up shots from there, at side and corner pockets alike. A ball can also get up to 0.94 px behind a side pocket's jaw,
    and once in 9,649 9-ball shots the cue ball stopped 0.24 px past a cushion (second check). Fix: find these crossings (T5). The guard
    for T3 alone misses those that end on the table.
36. **A joiner's balls are in the wrong order.** `PoolEngine.Initialize` lists the balls by number, not in the order the server has them.
    On the rail, two can end on the same place: 6 of 36 people who came to watch an 8-ball game saw that (second check). On the table
    the order decides ties, so after a re-spot the same shot can play differently: one ended 6.2 px apart, and the same with the
    server's order. Fix: send both orders, with the table and with each result: if two or more balls were potted after someone joined, their
    rail was in the wrong order 38 times out of 104, and never when the results carried it.
37. **The shooter's own screen can show the wrong winner.** Call a pocket and strike before the call has come back from the server, and the
    shooter's table ignores the late call and judges the shot with the top middle pocket. The server had the shooter winning; their own
    screen said they had lost. The ratings were right. Fix: the shooter's table takes the call at once,
    and ignores its own calls when they come back: a late one could undo a newer one.
38. **Leaving as the other player presses start still binds you.** Bob pressed start, gave up and left just as Alice pressed. His screen never
    showed a game, but the server ran one, and he was later forfeited for 20 points. The window is one round trip, or as long as the server
    takes to notice a dead connection: Alice broke, and could then forfeit him. Fix: as T35 says, and send who breaks, the rack and the break's
    draw only once both tables have confirmed (T25). Sent any sooner, a changed client that didn't like them could stay silent and get the game
    cancelled, until it liked the start.
39. **Shots don't leave quite along the line shown.** `CueSprite.GetPosition` cuts the cue tip to whole pixels before it is sent, while the
    line, the ghost ball and the hint use the exact one. The shot is off by 2° on average at a pull of 4, 0.9° at 20 and 0.2° at 120.
    The hint's steering puts it right today; without it, cut shots at a pull of 15 sent the ball off by a median of 3.4°. With the exact
    tip they were right. Fix: send the exact tip, before item 1, and keep the break's boost as it is.
    **Fixed: the random break power was lost.** The original cut a full-power break by 0 to 10 of its 120 at random, and moved a softer one up
    or down by as much. The code for it was here but had never acted, since the first commit: the window put the cue back, and the power with
    it, just before reading it. The server now draws it (item 64).
40. **Fixed: shots with a hint rolled about a fifth short.** Turning the ball towards the hint rounded its speed down every tick
    (`docs/divergences.md` row 64). Soft shots aimed at a ball now roll further than they did. If that doesn't play well, it can go back to the
    old way, and becomes a design choice like 19 and 34. T30 and T41 would then have to allow it.
41. **A ball already in a pocket's reach can still touch another** before the tick ends. 5 in about 86,000 shots, with a tiny effect (second
    check). Fix: it leaves the table there and then.
    For the same reason a potted ball can escape, if two are caught in one step and another contact ends it: 262 of 49,857 set-ups with
    speeds set by hand, but never in 960,000 played shots (second check).
42. **Fixed: a ball could crawl for minutes.** A slow ball that was still sliding could reach a state where each tick's exchange of speed and
    roll rounded to nothing, or went round the same few states for ever, so it neither slowed nor started to roll (`docs/divergences.md` row
    65). One soft shot crawled for 227 seconds. Now, when a slide comes back to an earlier state, the ball rolls on and stops by ordinary
    friction. It is the one agreed exception to the frozen spin, and only a ball that would have slid for ever is touched.
    `PoolContext.LegacySlideCrawl` is only for replaying the original.
43. **A struck cluster against a cushion can overlap.** With balls packed against a cushion, 17 of 400,000 made-up shots left two overlapping
    by over 1 px, by up to 4.3 px. `PoolBall.PutBackInsideCushion` also slid balls along the cushion, by up to 10 px. Fix: put the ball back
    along its own path. Whatever is left, the guards catch.
44. **Coming back to a rated game, you lose your buttons.** Bob dropped out and sat down again. Quit then left at once without asking, so he
    could be forfeited three minutes later, and that question is also the only way to ask for a cancel. Resign stayed grey (read in the code),
    as it does for anyone who takes over a seat. Both are set only when a game starts (`SaveCancel.HandleStart`,
    `PoolTableWindow.HandleStart`). Fix: set them from who is seated. Two more, read in the code. Exit Games, or closing the room's window,
    leaves a rated game without asking anyone (`RoomApplet.CloseRoom`), and so does closing or reloading the browser's tab. Fix: ask the same
    question. And an unrated table never offers a way to ask for a cancel (`SaveCancel.IsEnabled` waits for a count of finished games to be 0,
    and `Table._finishedGameCount` starts at 1). Fix: offer it, but not in training. Typing `/reconnect` or `/open` in the room's chat leaves a
    rated game without asking too (`RoomApplet.Action`; run). Fix: ask first.
45. **The spin mark can jump back.** After you have watched a turn, `English.Update` leaves your own mark and the received one as the same
    object. On your next turn, your own earlier message comes back from the server and moves your mark back to where it was, and that is
    the spin you strike with. Read in the code, and run on that class alone. Fix: copy the received mark, and ignore your own messages.
46. **The cue can shoot when nobody pulled it.** Run on the real table window with made-up messages:
    - Come back, or sit down, during the opponent's turn, and your own turn starts with the cue at their last aim, still pulled back. One
      tap on the power bar, or a right click on the cue, shot at a pull of 79. (`PoolTableWindow.RestoreMyTurnView`)
    - If time runs out while you pull with a finger, the pull is still on in your next turn. With ball in hand, dragging the cue ball
      shot it at a pull of 57 instead of moving it. (`OnTurnTimeElapsed` doesn't clear it)
    - If their time runs out just after they move the cue, that movement plays on into your turn: the cue turned 65°. (`CueSprite.Animate`)
    - Clicking a ball in training, to put the cue on it, moves the ball 6 to 9 px. So does a click with ball in hand.
      (`PoolArea.HandleMouseUp`) A slip of 1 px does the same, as the ball jumps to the pointer. Fix: move it only as far as the hand goes.
    - If time runs out while you hold a ball, it stays in your hand. Letting go of it in the other player's turn puts your own cue, live, on
      your screen in place of theirs.
    - Sit down in the middle of your own turn, and the spin mark is where the last player to send one left it.
    - In training, a pull made with the keys still counts as pulled after a re-rack, or after clicking another ball.
    - Clicking the cue ball when it isn't in hand throws your aim away (it went from 139° to 180°). So does dropping it where it can't go.
      (`PoolArea.HandleMouseDown`, `HandleMouseUp`)
    Fix: the game lays the cue only when T44 says so, always with nothing pulled and the controls fresh, and moves a ball only when it is
    dragged. The cue ball's spot is exactly on the line, which counts as past it, so a break dragged straight up or down from there would
    be refused: keep the ball a hair behind the line as it moves. Drawing only: the called pocket's arrow stays up after a resignation,
    into the next game. Fix: hide it when a game ends.
47. **Packed balls can be nudged after the stop is reported.** If the settle step's 16 passes don't finish, it goes on in the next tick, on a
    table that already counts as at rest: 2 of 600,000 made-up clusters, by at most 0.008 px, and none of 144,000 ordinary shots (second
    check). Fix: finish settling before reporting the stop. With sixteen balls touching along one cushion, which no real game reaches, it was
    up to 0.047 px (4 of 600 shots, run).
48. **The controls lose track of fingers and keys.** Run on the real table window, with real pointers and keys:
    - With one finger aiming and another on the power bar, either one moves both: the aiming finger moved 1 px and the pull went from 22 to
      84, and lifting it shot. Fix: each finger moves only what it took hold of. (`CanvasControl` doesn't look at which finger it is)
    - Hold an arrow key and click elsewhere, or leave the window, and the cue turns on after the key is up: 36° in 5 s.
      Fix: losing the focus lets go of the key. (`CueSprite.OnKeyRelease`)
    - If the phone takes a touch away, the ball or the pull stays held, and the next tap places it or shoots.
      Fix: a touch taken away puts back what it held, without a shot or a placement, and the other screens are told. The same goes for the
      mouse, if the window loses it mid-drag: the pull then followed the pointer with no button down (simulated).
    - A finger already on the spin ball when your turn starts moves the mark from where it was last time: it moved 1 px and the mark
      jumped 10. The spin ball also stays live while the balls roll. (`English.Follow`, `PoolTableWindow.OnStrike`)
    - The cue lies on top of questions. Clicking No where the cue crosses it does nothing, and a finger that slips 6 px there shoots.
      A pocket under the cue can't be called either, by mouse or by finger, without turning the cue away and losing the aim.
      (`PoolAimer.SetCueSprite`, `CueSprite.OnMouseDown`, `TouchCueGestures.Up`)
    - A double tap on the spin ball should clear the spin, but the mark comes back as the finger lifts: `OnPointerReleased` leaves out the tap
      count.
    - In training a finger can't bring a potted ball back (T38). The mouse can. (`TouchCueGestures.Down`)
49. **Questions and messages outlive their game.** "Do you want to resign?" stays open when the game ends, and Yes then resigns the next one.
    So do the question about groups and the one when you quit (read in the code). Fix: close them. A resignation still on the line does the
    same: sent in one game, it ended the next, unrated one (run). Fix: it says which game it is for. If the winner is away when the game ends,
    every screen says "???? wins the game", as the name comes from who is seated at that moment (read in the code). Fix: use the name of
    whoever sat there last. Resigning a practice game says "YOU wins the game", though training has no winner (T38; read in the code). Fix: say
    only that the game has ended.
50. **A second bounce in one tick can be lost.** A ball on a cushion's line may bounce off it once a tick (`PoolBall.HitOnLine`), so that a jaw
    can't bounce it for ever. But a cue ball that bounced off a cushion, hit a ball in the same tick and was knocked back went 5 px into the
    cushion, then was put back on it. `Obstacle.TimeToSegment` also uses the one bounce up just by looking at it. It happened 135 times in
    49,549 made-up clusters and 10 times in 120,000 ordinary shots (second check), but never at a straight cushion in 217,000 of the first
    check. Fix: use the bounce up only when it is taken, and allow another after any other contact.
51. **A ball can stop just inside a pocket's reach and stay up.** `PoolBall.CheckSlots` skips a ball that has stopped, and `CatchOverPocket`
    misses very small steps. So a ball stopped 13.996 px from a corner pocket's centre, where 14 is the limit, and wasn't potted: 181 of
    600,000 gentle shots aimed to stop just there, by at most 0.004 px (second check). Nobody could see it, but T10 can't be proved.
    Fix: look at the pockets once more as a ball stops.
52. **The other player sees an aim nobody is making.** If you strike before your last cue movement has been sent, it is sent when your next
    turn begins. The other player's screen then shows your old cue, still pulled back: 45 of 48 turns, with nothing touched.
    (`PoolTableClient.FlushAim`) Someone who joins is sent the last cue anyone moved (read in the code). Fix: forget what wasn't sent, cue
    or spin mark, when a shot or a turn ends, and tell the other screens whenever the game itself lays the cue or puts it back. If a
    player drops out while aiming and sits down again, their cue is laid afresh, and today the others go on seeing the old one.
53. **The other screens draw the cue wrongly.** Once a player has had a turn, their screen draws the opponent's pull one message late. Told 20
    and then 100, the power bar showed 100 and the cue was drawn at 20 (`CueSprite.Update` places the tip before it takes the new pull).
    In training, a watcher who sat there earlier sees the cue on the ball they used last, as the message doesn't say which ball it is on.
    Fix: take the pull first, and send the ball.
54. **Fixed: some 9-ball breaks always won.** The rack was the same to the last bit every game, and shuffling only changes the numbers on the
    balls, never the 1 in front or the 9 in the middle. Of 27,206 full-power breaks, 337 won at once, and all 337 won on each of 60 other
    shuffles. Anyone who wrote one down won every game they broke. The server now racks each ball a hair off its spot, differently each game,
    and sends the places (`docs/divergences.md` row 66). Those breaks now win 4.6% of the time, the best of them 35%, and the best break a
    search could find about 30%. Breaks in general win as often as before (1.2%) and pot 0.38 balls, not 0.32. Only right and down, because
    balls are drawn on whole pixels: a hair the other way would show as a whole pixel. If it doesn't play well, `LegacyExactRack` puts it back,
    and T25 changes with it. A program that reads the places could still work out a winning break, as it could any other shot.
55. **A dead connection can go unnoticed.** The server sends a sign of life every 30 s but never checks for an answer:
    `ServerHosting.MapYPoolEndpoints` sets no `KeepAliveTimeout`, which is then endless, and `GameConnection.ReadLoopAsync` waits for ever. So
    a player whose phone died can seem to be there until the network itself gives up, and T34's three minutes start late. Read in the code.
    Fix: close a connection that doesn't answer within the stated delay. The program answers by itself, so a quiet player stays. The player
    isn't told either: ten minutes after their own line died, their screen still showed a live game they had already been made to forfeit, and
    a real client noticed nothing in 40 s (run). Fix: a small message of the game's own, both ways and on both kinds of connection, as a web
    page can't see the connection's own signs of life. When it stops coming, the client says so and connects again; a page that has just woken
    waits for one more first.
56. **Screens leave out who is ready and what a game waits for.** Nothing shows that your opponent has pressed start: `ShowStatus` shows only
    the line for your own seat, and watchers get none. Someone who joins or comes back isn't told that a player has ball in hand or is choosing
    a group, as only the change itself writes that line (`PoolTableWindow.HandleStart` doesn't). Read in the code. A watcher's "alice has ball
    in hand." also stays up after the game has ended (run). Fix: write the line from the game as it stands, when it ends too.
57. **People who drop out stay on the list.** When a connection is lost, `Table.LeaveId` first calls `PruneStaleState`, which takes the player
    off the server's list, and then finds nobody to announce. So everyone else's list still shows them at the table, and shows them twice
    once they come back. Run with a real server and clients in one process. Fix: tell everyone first.
58. **An invitation outlives its table.** Alice opened table 1, invited Bob and left. Carol opened a table and got number 1, and Bob's yes put
    him at hers. The messages were run; that the window stays open was read (`InvitedFrame`). Fix: an invitation belongs to the table it was
    made at, and its window closes with that table. Join and Sit have the same gap, as they send only the table's number: Sit, pressed for an
    unrated 8-ball table that had just closed, seated Bob at a rated 9-ball one (run). The same fix.
59. **Coming back forgets "decline all invitations".** The setting is kept with the connection, so after a reconnect invitations arrive again
    while the box is still ticked (run; that the client never sends it again was read). The people you ignore are forgotten the same way (read,
    `RoomApplet.HandleDisconnect`). Fix: the client sends both again. It must not send a name twice (item 87).
60. **The offer to forfeit can come at the wrong time, and stays.** Nothing stops the waiting player's clock when a shot is struck
    (`PoolTableClient.OnStrike`; nobody calls `HandleStopTick`). So if the opponent strikes just before the three minutes are up, the offer to
    forfeit them comes up while the balls roll, and the server accepts it. The offer also never closes: play on, or start another game, and its
    button still makes the opponent resign (`ForceForfeitDialog`). Read in the code. Fix: stop the clock at the strike, and close the offer when
    T34's right ends. Resign also stays live after a game ends. Fix: grey it out.
61. **Practice tables don't say which game they are.** The table list and invitations show nothing for training, not even 8-ball or 9-ball
    (`PoolTableOptions.GetOptions`). Read in the code. Fix: show it.
62. **An invitation or a boot can go to the wrong player.** `RoomApplet.InviteOrBoot` looks the name up without minding capitals and takes the
    first it finds, but "bob" and "Bob" are two accounts. Read in the code. Fix: match the name exactly.
63. **Play Now complains about every table it can't use.** `Room.DoPlayNow` tries each table in turn as if you had asked for it, so three
    private tables gave three "You cannot join a table you were not invited to" messages before it opened a fourth. Run. Fix: pass over
    those tables without a word.
64. **Fixed: a whole 8-ball win could be replayed.** The 8-ball rack is the same to the last bit every game, so the same shots always ended the
    same way. A search found an 8-shot win in seconds, and against the real server it won 20 of 20 rated games without the opponent getting a
    turn. The random break power never acted (item 39), and the original left it to the shooter's own client, which a changed one could skip.
    The server now draws how the break's power varies as the game starts, in fine steps, and every table applies it, so the break is still
    played at once (`docs/divergences.md` row 67). That win worked in 0 of 4,000 games, and full breaks pot a ball 3.3% of the time, not 3.8%.
    From the last press of Start until the game begins, the bubble over the table says "Starting game...": T35's confirmation (items 10, 18, 28
    and 38) can use the same moment. A changed client can read the number as the game starts and pull to allow for it: the same win then worked
    in 3 of 4,000. It can also try breaks out by itself first, as it can any other shot. 8-ball's rack stays exact, as decided. If the draw
    doesn't play well, `LegacyBreakPower` takes it away, and T25 changes with it.
65. **A late shot can count in a later turn.** A strike doesn't say which turn it was made for. If the line stalls, the time runs out, the
    opponent plays and misses, and only then the old strike arrives, it is played on the new table. In a test of the game's own code all
    356 old strikes that were still possible were accepted. It needs item 17's server clock, so it can't happen today. Fix: every move says
    which turn it is for (`PoolGame.TurnNumber`), and the server refuses one from an earlier turn.
66. **There is no aiming help from a pocket's mouth.** `PoolAimer.ComputeAim` only looks for balls while the cue ball is inside the area ball
    centres can normally reach. Resting in a mouth it is outside that, so the line stops short: no ghost ball, no hint, and no ball named in
    968 of 968 aims (run). It is rare: the cue ball stopped in a mouth in 280 of 71,626 random shots. Fix: start looking from wherever the
    ball is.
67. **A dead screen can look alive.** Log in again elsewhere in the same room, and the old screen shows one alert but still says "Connected",
    with the game running and buttons that do nothing. The same happens when the server closes a player's session, without even the alert
    (`RoomClient.OnChannelClosed` tells nobody). Run. Fix: say so, close the tables, and offer the way back.
68. **The game tries to reconnect only once.** If the line is still down at that moment, it never tries again, and Play Now does nothing: only
    typing `/reconnect` helps (`RoomApplet.HandleDisconnect`). Run. Fix: keep trying, more and more slowly, and show a button. Item 55's fix
    needs this too. But a phone that wakes up and tries again by itself would throw its own player out of the game they had gone on with at a
    computer (run, with a store that accepts both sign-ins; today item 81 hides it). Fix: a retry says which login it carries on from, and the
    server refuses it if there has been a newer one from another screen, even before a restart. A line that drops while signing in again counts
    as a lost line, not as a refusal: today the sign-in is then forgotten and the retries stop (run).
69. **A booted player is still offered Watch and Join.** Both are refused when clicked (`TableList.CanvasMouseUp`, `PaintSeat`). Run. The Watch
    button in a player's information window is always live too, even for someone at no table (`InformationFrame`, read). The room's list also
    keeps Watch live at a table you are already at, and Play Now in a full room with nothing to join; and it shows a full protected table just
    like a public one (run; Play Now read). Fix: grey them out while they would be refused, once the player knows of the boot, and show the
    privacy.
70. **Leaving one of two tables hides the other.** The player list then shows no table for someone who is still at one
    (`RoomApplet.DoLeaveTable`). Run. Fix: show the one they are still at.
71. **A boot reaches people who were never at the table.** `Room.DoBoot` looks the name up in the whole room. In a test, one host's 1,001 boots
    all reached a player who was in a rated game at another table, ignored that host and had turned invitations off, and nothing stopped the
    host; each one opens a "You have been booted" window (read). Fix: only bar someone who isn't there, without a word, and limit boots as
    other messages are.
72. **A player who was away never hears how their game ended.** Forfeited, cancelled on, or cancelled because both had gone: each time the one
    who came back got only the room's welcome (run). Their rating may have changed. One who was already back in the room, but not yet in the
    seat, was forfeited ten seconds later: 20 points lost, and not a word (run). Fix: tell them at once if they are in the room; if not, keep
    the result and tell them as they come back. If their connection had died without the server noticing, the result goes down the dead line,
    and their next screen hears nothing either (`Table.HandleStop`; run). Fix: tell them again when they come back, with the game's number, so
    that no screen reports it twice (T24).
73. **Not part of the rules, but broken.** "Instant messages from friends only" blocks everyone, as nothing ever fills the list of friends
    (`ClientSession.Friends`, run). The room's "Learn More" button does nothing (`RoomApplet.Action`, read). The table's Help button opens
    `saddam.virtuaserver.com.br`, an outside site, unless `intl_host` names another, and always does in kids' mode
    (`PoolTableWindow.ProcessEvent`, read). Exit Games in the browser opens `close.html`, which isn't there (`RoomApplet`, read). Fix: mend
    them or take them out.
74. **The aiming preview can spoil the break on the shooter's own screen.** `PoolAimer.ComputeAim` works out the line with copies of the balls
    that share the game's `PoolContext`, so it overwrites the break's boost. That is harmless while aiming, but a shot with the space bar
    leaves the cue active while the balls roll (`CueSprite.DoStrike` lets go of the cue before `Strike` looks whether it is pulled). Tap an
    arrow key or resize the window before the cue ball reaches the rack, and the shooter's screen plays another break than everyone else's,
    until the server's result puts it right: balls were up to 231 px out at a pull of 116, 127 at 70 and 49 at 40. After a mouse shot nothing
    happens (run). Fix: a context of its own for the preview, and switch the cue off after every shot. The boost itself stays as it is.
75. **The aim can look straight through a ball.** `PoolAimer.ComputeAim` goes along the line in steps of about 20 px and misses a contact that
    falls exactly at the end of one: it isn't before the end of this step, nor after the start of the next. Of 1,576,110 aims at a ball in the
    open, 29 found nothing, so there was no ghost ball and the strike named no ball (run). On a break that also loses the boost (read). Fix:
    count a contact at the very end of a step.
76. **The host can miss that an invitation was declined.** `RoomClient` shows a decline only while it remembers inviting that player, and it
    forgets when the player reconnects, or after the first of two declines. The host heard of 1 of 2, and of none after a reconnect (run). Fix:
    show every decline.
77. **A refused seat says nothing.** `Table.DoSit` turns people away without a word: at a protected table whose privacy they hadn't been told
    (item 29), at a seat being kept, or at one just taken. Pressing Sit then does nothing (run). When a Join is refused, the Sit sent with it
    takes a seat at the hidden table 0 instead, and keeps it after the player has gone (run, no visible effect). Fix: answer every refusal, and
    ignore the Sit if they aren't at the table (the room's list always sends a Join before a Sit, so a Join from someone already there passes
    in silence). More refusals without a word: inviting someone who ignores you (`Room.DoInvite`), joining a table you are already at
    (`Table.JoinId`), and asking to cancel, resigning or answering yes when no game is running (run); and pressing start with nobody opposite
    (read). Same fix, but for the first say only that they aren't taking invitations.
78. **Not a bug: part of the frozen spin.** With backspin, about 1 pull in 60 stops well short of the pulls just softer and just harder.
    Straight along the table with 4 steps of it, a pull of 34.66 rolls 385 px, 34.68 rolls 156 and 34.72 rolls 370; the worst of 1,600 pulls
    stopped 546 px short, with 2 steps (run). As the backspin runs out, a tiny rest of it can stick, and the ball slides nearly to a stop
    instead of starting to roll (`PoolBall.SlideStep`). The original does the same. T31 keeps it.
79. **The cue can shrink to nothing.** A new cue points away from (275, 148), one pixel from the middle of the table
    (`CueSprite.ResetPosition`). Put the ball in hand down exactly there and the cue has no length: no line, nothing for the mouse to take hold
    of, and the arrow keys, the pull and the space bar do nothing until you right-click a ball, use a finger or move the ball again. Letting go
    of a dragged cue exactly on the ball's centre does the same (`PlaceTowards`), but there an arrow key cures it. Run in the real window, but
    for moving the ball again. Fix: give the cue a stated direction then.
80. **Holding an arrow key wipes the pull.** Pull the cue with the mouse while the left or right arrow key is down, and within 30 ms it is back
    at rest, though the power bar still shows the full pull. Letting go doesn't shoot, and the bar stays up
    (`CueSprite.ApplyDirectionalHoldStep`: `Rotate` puts the tip back). Run in the real window. Fix: a left or right key that was already down
    when the pull began leaves the pull alone, however long it is held. Pressing left or right once the cue is pulled still puts the cue back,
    bar and all, as today: that is on purpose (`CueSprite.DoChangeDirection`).
81. **A sign-in runs out in the middle of a game.** It lasts 24 hours from the password, however busy the player is, and only the newest one
    counts (`AccountService.SessionLifetime`, `LoginAsync`). Whoever has been on for a day, or has signed in on a second screen since, must
    type the password again after a drop, while T34's three minutes run. Run on the real account service, and the prompt in the real room
    window. Fix: using it keeps it alive, and each screen has its own.
82. **One refused sign-in, and a screen never reconnects again.** `RoomApplet.OnAuthenticationFailed` sets `_disconnected`, and signing in
    doesn't clear it: only typing `/open` or `/reconnect` does. At the next drop that screen doesn't try to come back (run). And whoever
    presses Cancel in the sign-in window that comes up then has nothing left on their screen to bring it back (run, on a computer and a phone).
    Fix: clear it once signed in, and offer the way back until they are.
83. **A new request to cancel doesn't wait for the answer to the last.** Item 16 has a player asking again after each No. The server also
    passes on requests while one is unanswered (`Table.DoCancelRequest`): 72 in one turn all reached the opponent (run). Their screen asks one
    question at a time (read), so each No would bring up the next. Fix: refuse a second request while one is open.
84. **The host can boot themselves.** Their own name is in the list (`RoomApplet.OpenBootFrame`, read) and the server accepts it
    (`Table.DoBoot`): they are off their own table, barred from it, and someone else is host (run). It is in the list for inviting too, and
    they can invite themselves (run). Fix: leave the name out of both, and refuse it.
85. **Two small gaps in inviting.** A typed name that isn't in the room does nothing, without a word, for an invitation and for a boot
    (`RoomApplet.InviteOrBoot`). And an invitation to someone already at the table shows only an OK button, with no way to decline
    (`RoomApplet.ActionInvite`). Read in the code. Fix: for an invitation, say that nobody of that name is there (a boot may bar someone who
    isn't, T43), and offer both answers.
86. **The boot and invitation windows go out of date.** The Boot list is filled once (`RoomApplet.OpenBootFrame`): newcomers are missing and
    people who left stay. The Boot and Invite windows (`IdFrame`) stay open when their table closes, the host leaves or a rated game starts,
    and one left over from a closed table 1 booted Carol from the next table 1. An invitation stays open when the player is booted while at
    that table. With two open, Bob accepted one and closed the other, and the host read "declined" while he was at their table
    (`InvitedFrame.Close`). Run. Fix: the list follows the table, each window closes once it no longer applies, closing it that way declines
    nothing, and accepting one invitation to a table closes the others to it. A boot while the player is away must not close it (T43 keeps that
    hidden). Item 76's fix must not show a decline from someone who has no invitation open.
87. **Un-ignoring someone can fail.** The server keeps a list and adds the name each time (`ClientSession.IgnoredNames`), but un-ignoring
    removes it once. Ignore someone in the message window, then tick and untick the box in their information window: they look un-ignored, but
    their invitations still vanish without a word (run). Fix: keep each name once.
88. **A bad shot timer opens an untimed table.** Tick the timer and type 0, -5, letters or nothing, and the table opens rated and untimed,
    without a word (`TableCreator.ToTableOptions`, `PoolGame.GetTimer`; run). Fix: say what it takes, and don't open the table until it is
    right.
89. **A ball rolling along a long cushion can bounce off a side pocket.** The far jaw's tip lies exactly on the cushion's line, so the ball
    hits it head on (`Obstacle.TimeToSegment`, `LineSegment.Intersect`). With the cue ball on the top cushion at (150, 45), shot straight along
    it at a ball at (450, 45), it turns off by about 73 degrees at the pocket and hits nothing: a foul. Half a pixel lower it pots the ball.
    The same at every pull tried (30 to 120), in both directions, and when aimed within 0.01 degrees of the cushion's line (run). A dragged
    ball lands on whole pixels, and 45 is the line, so ball in hand can do it. In random play it is rare: 4 in 97,876 shots. Fix: as T41 says,
    a ball moving along a cushion's line passes the tip of a jaw that ends on it.
90. **There is no aiming help at a ball in a pocket's mouth.** If the cue ball would meet it with its own centre already in the mouth,
    `PoolAimer.ComputeAim` throws the contact away, as it lies outside `_playAreaBalls`: no ghost ball, and the strike names no ball. Of 7.3
    million shots that hit a ball in a mouth first, 341,488 named none, nearly all at the side pockets (run). Item 66 is the same with the cue
    ball in the mouth, and its fix alone doesn't cure this. The other way round, 181 of 9.8 million aims named a ball although a jaw was in the
    way (run). Fix: follow the line into the mouth, up to the first jaw or cushion.
91. **The very softest contacts can go unreported.** With the cue ball resting against another ball, a soft tap into it moves both, but reports
    no ball hit, so it is judged a foul (`PoolBall.TimeToBall`): mostly at a pull of 0.1 px or less, in 112 of 400 at 0.2, never from 0.25 up.
    A cue ball that dies on a ball in about the last 0.07 px of its roll can go unreported too, at any pull. An honest hint nearly always hides
    that, but a shot off a cushion first names no ball. Run. Fix: with item 7's.
92. **The aim looks straight through a ball the cue ball is touching.** `PoolAimer.ComputeAim` counts only contact times above zero, and for a
    touching ball the time is zero. With the two placed exactly touching, 170 aims into the ball never named it: 60 named the one behind and
    110 none, though the shot hit it first every time. After ordinary shots, 21 of 3,311 such aims missed it, all with a gap under 0.001 px.
    Run, on a copy of the search. So the ghost ball is wrong or missing, the break's boost can be lost, and item 3's fix would refuse an honest
    shot. Item 75's fix doesn't cure this. Fix: count a contact at time zero, unless the two are parting.
93. **A boosted break pulled exactly 1 px isn't varied.** `PoolGame.VaryBreakPower` divides the boost out again, and rounding leaves the pull a
    hair under 1 px, where it stops varying. At 1.01 px it varies as it should, and without the boost so does 1 px. Run, in every direction
    tried. At the other end, a pull that rounding (item 3) has left a hair over 120 can be played as up to 120.72, past full power (run). Fix:
    allow for the rounding at both ends.
94. **A shot that arrives late is cut short.** If the strike reaches a screen late and the result doesn't, the balls jump to where they end, as
    the result stops them at once (`PoolTableClient.Handle`, `PoolGame.DoNotifyTStat`). Held up for 0.3 s they jumped by about 3 px; for over a
    second, by up to 90 px, or a ball vanished into a pocket. Held up for longer than the shot lasts, it never showed at all (run in the real
    window). Fix: play the shot out first, then use the result and show all that comes of it (whose turn it is, who won, the new ratings), up
    to T16's late-shot limit.
95. **In training, the aim can crash.** Strike a ball softly, so that it stops short of the ball it was aimed at, then aim the cue ball at it:
    every movement of the cue throws an exception, there is no line or ghost ball, and the power bar can stay empty. The shot sent was still
    right (run in the real window). `PoolAimer.CloneBall` copies `BallCollided` but not which ball or where, so `PoolBall.ResolveBallCollision`
    takes it for a hit on the cue ball at no place at all. Item 1's fix, forgetting the hint after the shot, should cure it. Fix: check that it
    does, and don't copy it.
96. **Two status lines are wrong.** While your opponent chooses solids or stripes, you see their name with an X after it, as in "BobX": the
    text that belongs there (0x11c5) is in none of the 50 languages, and a missing text reads "X" (`PoolTableWindow.OnChooseGroup`). And on a
    turn without ball in hand, one click on the cue ball turns "Shoot!" into "Shoot Again!" before any shot (`PoolTableWindow.ShowTurnHint`).
    Both run in the real window. Fix: write the missing text, in every language, before item 56's fix shows that line to more people; and say
    "again" only after a shot.
97. **Some messages don't say which table they mean.** A player can be at several, but "has declined your invitation", "has invited you to sit"
    (shown to someone already at the table) and eight of the server's refusals, such as "You are not the host", leave the table out
    (`Room.DeclineInvite`, `Room.DoInvite`, `RoomApplet.ActionInvite`, `Table.JoinId`, `DoBoot`, `DoInvite`, `DoChangeTablePrivacy`). (Read in
    the code.) On a phone or tablet showing the game alone, the question about a cancel, the offer to forfeit and "bob wins the game" don't say
    it either, as the window's title is hidden there (`PageWindow`, `YesNoDialog`, `GameOverDialog`; run). Fix: name the table in each, and
    send its number with a decline.
98. **Documents and tests to change along with the fixes.** `docs/protocol.md`: the time-out, strike and turn-number fields, the snapshot, and
    when the rack and the break's power are sent (15, 17, 38, 65), and every other message the fixes change (12, 16, 18, 26, 29, 36, 49, 53,
    55, 58, 68, 72, 97, 100, 101). `docs/divergences.md`: rows 13, 20, 32, 45, 47, 48, 54, 64, 66 and 67, and the kept quirks behind 7, 41, 44
    and 57. `baselines/README.md` and the README's parts on fuzzing and on the 64-bit wrap (4). The tests that expect the client to send
    time-outs (17), those on 24-hour sign-ins and on declines, and `LobbyTests.TablePropertiesKeepWirePropertyOrder` (8), `GalleryRoomTests`
    with an empty timer box (88) and practice tables (61), `ForceForfeitWhenTheOpponentLeavesOnTheirTurn` (27), `HubButtonsGoToTheTable` and
    `AbortDialogButtons` (44) and `RemoteCueIsShownAndAnimated` (53). Out of date already: the README's Play Robot button, which no table
    offers. Listed by two looks, not yet checked line by line.
99. **Quit can stop working.** In a rated game, press Quit or the window's X and then "Never Mind", or ask to cancel and be refused. From then
    on both do nothing in that window, even once the game is over, and on a phone the table's menu is empty. `YahooTableFrame.Close` lets go of
    its table even when `Exit` was called off. Run in the real window. Fix: let go only once the table has closed.
100. **The first cue at a table has no length.** Until someone moves a cue there, the server sends newcomers the cue (0,0)
    (`PoolTable.DoUpdateGame`, `CueSprite.ApplyRemoteState`). A watcher who comes in then sees no cue until the next game, or until they come
    in again. A shooter who drops out and sits down again has none to take hold of, until they drag the ball in hand or press an arrow key;
    right-clicking the ball doesn't help. Run in the real windows. Item 52's fix would still miss a watcher who arrives before the laid cue is
    sent. Fix: the server holds the laid cue from the start of the shot, and sends that.
101. **Only the player who may forfeit the other is told so.** When T34 gives a player the right to cancel or forfeit, neither the player it is
    over nor anyone watching sees it (`SaveCancel.HandleTick`, `ShowForceForfeitDialog`; run). Fix: the server says when the right begins and
    ends, and every screen shows it.
102. **9-ball can't be chosen in 19 of the 50 languages**, nor can 9-ball training. Text 0x179d is a switch, not a text: 9-ball is offered if
    it says "y" (`PoolTableCreatorDialog`), and in those languages it was translated. The window was run in seven languages; the rest were read
    from the dictionaries. Fix: offer 9-ball whatever the language.
103. **Small windows on a phone or tablet leave no spin mark.** With small windows on, the game shown alone has no spin ball, and its menu
    doesn't offer it: spin can only be seen and set by leaving full screen. Run at four screen sizes. Fix: show it there too.
104. **A long description is cut off** in the list of tables: 180 characters need about 710 px of the 653 there are, and the box takes 1,024,
    some 3,670 px (run). The table's own window never shows it. "Who is Watching" is cut off too, after about four long names (run). Fix: show
    both whole, and the description at the table as well.
105. **`follow` in the address acts again after a dropped connection.** Bob had followed Alice to her table, left it and sat at another. When
    his connection came back, he was put at hers again (`RoomApplet`; run). Fix: follow once.
106. **Setting the server's clock back can cut players off.** The flood limits compare times of day (`FloodRecord`), so once the clock steps
    back, an old message looks newer than the last one, and a player who has sent 150 of a kind since they came in is taken for flooding. With
    the clock set back ten minutes, the next switch of windows got one banned for five minutes in the middle of a game (run). Fix: measure the
    time passed, not the time of day, here and in T33's and T34's clocks.
107. **Create Table stays on offer in a full room.** With all 255 tables open it is still live, and only then refused, with a message (run).
    Fix: grey it out until one closes.
108. **Other languages say the wrong thing.** The window that tells a player they were booted says "you were started up", as of a computer, in
    25 of the 27 languages compared. In French the waiting player may "force your own resignation"; in Russian the forfeit button says
    "deprivation of liberty"; "Decline" reads as "decay" in several. In all 49, texts made of pieces lose the spaces between them, and some
    show a `\n` (`ui_messages.tsv`; run in five languages, the rest read). Fix: translate them again, and join pieces in one way.
109. **Two messages say what isn't so.** "Your opponent has abandoned an unfinished rated game" comes up over an opponent who is sitting there
    and only slow (`SaveCancel.HandleTick`), and at unrated tables too once item 27 is fixed. And when a table is made private, "Only people
    you have invited may play at or watch your table now" appears although an uninvited watcher stays, as T43 lets them. Both run. Fix: say
    what happened, and what the setting does.
110. **A changed client can ask for the game to be saved.** The opponent is asked to agree, and then everyone reads "Game saved.", but nothing
    can be saved: the game is over (`Table.DoCancelRequest`, `DoCancelResponse`; run). Fix: refuse it.
111. **A page from before an update isn't told why it can't connect.** The server answers "wrong version" or "no such room"; the client drops
    the reason and says only that it can't connect (`RoomApplet.ConnectAsync`, read), and item 68's fix would then try for ever. Fix: show the
    reason, and offer to load the page again.
112. **On a phone or tablet, a cancelled game ends without a word.** "Game canceled." and "Cancel requested" go only to the chat, which is out
    of view while the screen shows the game alone (run at three sizes). Fix: show them over the game, as a win is.
113. **Long names are cut off, so two players can look the same.** A name may have 32 characters. A seat shows about ten of them, at the table
    and in the room's list, the lists at the table about 24, and the room's list of players about 18. Two names that differ only at the end
    can't be told apart, not even to boot one (run). The original cut them too. Fix: show the whole name when the pointer or a finger rests on
    it, and in the boot list always.
114. **Two balls that close very slowly sink into each other.** Touching and closing slower than about 1/256 px a tick, they aren't seen to touch,
    as that speed squared rounds to nothing (`PoolBall.TimeToBall`). They sank up to 0.12 px, for up to 47 ticks, in 2.6 million shots (run).
    Found by the proofs. Fix: a pair more than 1/64 px into one another that is still closing meets at once (T41). Then 0.05 px at most.
115. **A ball that has all but stopped can get a jolt of roll.** Under 0.11 px a tick, the direction the game works out for its speed can come out
    up to twice too long. If its roll lies within about 10 degrees of that speed, the sliding formula then makes the roll longer in one tick: by
    up to 1.32 times and 2.45 px a tick in a million random shots (run), and never by more than 2.42 times (proved). Found by the proofs. It is
    part of how spin turns into speed, so it stays (T31), and T7 counts it, unless you say otherwise.

### Found in the server afterwards, and fixed

Two reviews of the finished code, on 24 December 2026, found more. What belonged to this work is fixed, with a failing test first: a cue that no controls
can make, a screen kept out by its own dead connection or by an open settings panel, a sign-in under way as a rated game ends, a server that closed
without a word, and smaller things in the windows. The items below are older than this work and have nothing to do with the balls or the rules. They were
read in the code first, and then fixed, each with a test that showed it (`BanTests`, `LimitTests`, `UpnpPortForwardingTests`, `DatabaseTests`). Two more
reviews, of those fixes, found the parts that begin with "Also".

116. **A ban or a mute could be shortened by its own player.** An automatic one (a flood: a mute or a ban, five minutes at most) replaced whatever ban
    there was for that name, and for every name with the same address (`PoolStore.BanAsync`). So a permanent mute ended five minutes after a flood. One
    that ran out also deleted every other from that address. Fix: the one that lasts longer stays, and only what is over is deleted. A short ban still
    keeps out a player whose mute lasts longer, and they are still muted afterwards. An admin can cut a ban short with a shorter ban, and a mute with a
    shorter mute, but only for the player they name. Also: a mute of a few minutes no longer takes the place of a ban, and one that is long over isn't
    turned into a ban when somebody else at the address is banned.
117. **Some requests had no limit:** a player's information (each asks the database), error reports (each written to the log in full), and most of what
    is asked of a table, with every move of the cue. Fix: the flood limits that chat and invitations have. The client sends one move of the cue a second;
    the limit is 150 in two seconds. Of error reports the log gets nine a minute from each player, 4,000 characters of each, and nobody is banned for
    them. Also: the limits count what a player asks in all rooms together, and go on for a minute after they leave, as coming in again used to start
    them afresh. A connection that opens 60 rooms in three seconds is cut: before a sign-in nothing else had a limit. The client answers every ping by
    itself, so two players could have a third banned by pinging them: answers that are too many are now only dropped. And a muted player could still
    write to others in a table's description and in the answer to an invitation: now nothing they write arrives.
118. **An admin's ban or mute only reached a player in the same room.** Elsewhere it was written down, but they played on until they signed in again.
    Fix: it reaches them in every room, and as they sign in.
119. **The router's port forwarding wasn't tried again** once a renewal had failed, so players from outside were cut off when the lease ended. Fix:
    whatever fails is tried again every minute, for as long as the server runs. It looks for the router again too, as one that has been started again may
    answer elsewhere, and one that wasn't there at first is found later. Also: an odd answer to the search, from anything on the network, stopped the
    whole server, and so did a lease of over three months in the settings. Now such an answer is passed over, a lease is a week at most, and nothing that
    goes wrong with a router ends more than that try. A trouble goes in the log once until it is over. Each forwarding is noted as soon as the router has
    it, so that none is left there when the server stops. One without an end is asked for again every half an hour, as a router may forget those too.
120. **A chat message could be 65,535 bytes long,** and went to everybody in the room. Fix: what a player says is cut at 1,024 characters, which is what a
    text box holds, so nothing that was typed is lost.
121. **The list of ignored names had no limit.** Fix: the server keeps 1,000. The player's own screen goes on hiding the others.
122. **What nobody came back for stayed in memory** until the server was started again: a game's result for a player who never returned, and the names a
    host had booted who never came. Fix: a result waits 30 days for its player, and of those a player hasn't heard, the newest 50 wait: T45 holds
    within that. A host can keep 1,000 players away who aren't in the room (whoever is there can always be booted), and names that nothing goes by any
    more are forgotten.

### Found by playing and testing it, and fixed

123. **The game loop could end in a crash.** After waiting five seconds for it to finish, `GameLoop.Dispose` threw its queue away even if it was still
    running. Seen once (run), on a very busy computer, where the loop can take 2.5 s to notice that its queue has been closed (run). Only the tests do
    this: a server that closes doesn't throw the queue away, and was only slower. Fix: a loop that still runs keeps its queue, and it is asked to end
    with a work item, which wakes it within 55 ms on the same busy computer (run). Work given to a loop that is gone is ignored.
124. **A potted ball flashed across the table.** With smooth motion on, a ball let onto the rail was drawn on its way there from its pocket, straight across
    the table, for one tick: a frame or two. It could come at any moment up to 0.6 s after the pot. As old as smooth motion. Fix: T47.
125. **Whoever came to a running game saw no balls.** Each ball appeared only as it first moved, for a watcher and for a player who came back. The
    rewrite of the table's window brought this in: it showed the balls when a game started, and no longer when someone came to one. Fix: T47.
126. **In a small browser window clicks can miss.** If the page is smaller than the room, the first click scrolls the page by the height of a title bar,
    and so lands beside what it was meant for (run). So does every click on a window behind another. Not on a phone. Fix: a click no longer scrolls the
    page; it still scrolls to a window that the game brings up, now with its title bar.
127. **Closing the server sometimes takes three seconds longer than it should** (20 of 60 times, run). Whoever connects just after the others have been
    told that it closes hasn't been told themself, and it waited for them all the same. Fix: it waits only for those it has told.

128. **One computer can open as many connections as it likes.** Item 117 limits what one connection and one player can ask, but a program that connects
    again and again gets round that: each connection can write a line in the log and have a sign-in looked up in the database. As old as the server.
    Fix: 200 connections at once from one address, as many new ones a minute, and 1,000 in all; five times that on the web port. A connection opens
    60 rooms a minute at most. That stops one program on one computer. Many computers together can still fill the server, but not overload its memory.

129. **Nothing limited how often a password is tried.** The account pages checked as many passwords, and created as many accounts, as they were sent.
    So a program could guess at a password without end, and as each check is made slow on purpose, it could keep the server's processor busy too (read
    in the code, not run). As old as the server. Fix: ten wrong ones for an account from one address, then one every three minutes; 100 an hour from an
    address, and for an account; 30 new accounts an hour from an address; half the processors at most check passwords. Whether the name or the
    password was wrong is no longer said. With it came rules for new passwords, stronger hashes, and tokens stored as hashes. Another password
    now also takes the player's other screens out of the rooms (`docs/divergences.md`, row 110). Two gaps this left are closed too: a recovery code
    replaces a forgotten password (row 111), and the server can get or make a certificate, so passwords needn't cross the internet in the
    clear (row 112).

## Design

**C# stays the source.** The physics moves into a small kernel, `src/Common/Pool/Kernel`: static functions over plain
structs, integers only, no callbacks, bounded loops. `PoolEngine` and `PoolBall` become a shell that calls it and raises
events. An analyzer rejects anything outside that subset.

**The rules get the same treatment.** Judging a shot becomes a pure function from the table, the turn and what happened to the next turn
or the result. So does deciding whether a command is allowed: from the game, the sender, the command and the time to the new game or a
refusal. Neither has any geometry, and both have few cases, so these are the easy proofs. What each screen shows and offers (T45) becomes
one of the game, the table and who is looking. The player's controls (T29, T44) become one too: from the cue, the pull, the spin mark, the
ball held and each press or message, to what is shown and sent.

**Proofs are about the C# that ships.** A Roslyn tool translates the kernel into the proof language. The proofs are written
against that output, and the build fails if it is out of date.

**Proof tool: Dafny**, because most of this is loops, array invariants and termination, which it automates. Lean 4 is the
fallback: it trusts less, but takes more proof work. Two tools that verify C# directly turned up. CsFv's licence is
non-commercial. CsVerify is MIT, new and little used, so it gets a short trial in phase 0; if it copes, no translator is needed.

**Guards make the hard theorems provable.** Sixteen balls colliding in rounded arithmetic may break T3 to T6 in cases too
tangled to exclude by proof. So each step checks its result before committing it. If a rule would break, the balls
involved keep their last valid positions for that step and lose the velocity that was closing them. Any ball that has moved into one of
those places goes back too, and so on. The last positions were valid together, so the new ones are too, and the rule holds always.

T7 and T8 get no guard of that kind. The kernel's numbers have limits of their own (64 px a tick for a speed, 256 contacts in a tick, a number
of ticks for a shot), several times what any legal shot has reached. They make T7 and T8 hold whatever happens. We also try to prove that they
are never reached, and count it if they ever are. The proofs show it of the speed for most shots (T7, under "Settled" above), and not of the ticks.

A guard only changes a shot that would have broken a rule. Every firing is counted, and we also try to prove each guard
unreachable. Any that we can't is listed as such. On a step where one fires, T11, T30, T31 and T41 give way to it. None may fire where only
two balls, or a ball and a cushion, meet: those cases are proved without guards, so a guard can never take the place of ordinary play.
With three or more, the contacts are taken in order first, and a guard acts only if that would still break a rule. A step runs from one
contact to the next.

What came of that: a guard does nothing in any tick that starts with no two balls more than 0.156 px into one another and no ball far past a
cushion. That a shot always keeps to that, even with only two balls, is not proved. None acted in 600,000 random shots.

## Phases

### 0. Trial of the tools

- Done: the projects target .NET 11, whose SDK is on this PC.
- Prove three samples: `Fixed64.Sqrt` is exact, `IteratePlayArea`'s loop ends, and the time-to-ball root is never late by
  more than a stated error.
- Try CsVerify on the same three samples. If it copes, phase 3 is not needed.
- **Go/no-go:** all three verify repeatably. If the third doesn't in Dafny, try it in Lean before anything else is built.

### 1. Close the holes

- Fix the items above, except 5 (proof work), 19, 34 and 78 (design choices), and 11, 33, 40, 42, 54 and 64 (done), each but 98 with a
  failing test first and a row in `docs/divergences.md`.
- Define the legal strike in one place. The server and the clients both apply it: out-of-range power, spin
  or a bad ball index is refused. The other commands are checked the same way (item 8).
- **Done when** shots without a hint, that hit none of these bugs, replay bit for bit as before, and the reproductions no longer fail.

### 2. Extract the kernel, with no change in behaviour

- Move today's engine, with its 17 `Legacy…` switches, into the tests as the frozen original for the Java traces and old
  recordings. Production code never turns those switches on, so the kernel has none.
- Replace `YIVector`'s hidden length and angle cache with explicit values. Where a stale value is used today, name it and
  keep it.
- Replace the remaining float steps with integer ones: identical where possible, a divergence row where not. The spin, the boost, the cushion
  bounces and the constants must come out identical (T11, T31, T39).
- **Done when** old and new match bit for bit, every tick, on the recorded shots and millions of generated ones. This is
  the fuzzer's last job: comparing two engines, not hunting for bugs.

### 3. Build the translator

- Translate the kernel, then run the translation against the C# on the same shots and on edge-case integers. Any
  difference fails the build.

### 4. Prove, in dependency order

1. Arithmetic: rounding error of multiply, divide, root, normalise and the trigonometry tables (T2, T11), and the constants (T39).
2. Termination and pure-function structure (T1, T9).
3. One ball: the strike, friction, cushions, pockets (T3, T6, T10, T29, T30), and spin and cushion bounces against their frozen copies
   (T31, T11).
4. Two balls: contact time and response (T4, T5, T11, T29, T41).
5. The full table with guards (T3 to T6).
6. The whole shot: speed, energy, rest and stopping (T7, T8, T12, T13).
7. Between shots: re-spots, reports, results, moves and the rail (T14 to T17, T32).
8. Turns, scoring and everything around the game (T18 to T28, T33 to T38, T40, T42 to T46). These need only step 2, so they can be done early.

Each step lands separately and is useful alone. Steps 4 to 6 carry the risk.

### 5. Retire the fuzzer

- **Test the proofs themselves:** put each bug from divergence rows 54 to 67, and each item fixed in phase 1 but 73 and 98, back one at a
  time. A proof must fail each time.
- Then delete `tools/YPool.PhysicsFuzz`, `tests/Common.Tests/Fuzz`, `tests/Common.Tests/Reference`, `PhysicsFuzzTests.cs`, `baselines/fuzz`
  and the README's part on fuzzing. First move `FuzzShot` out, as three other tests use it.
- Keep the recorded shots as a fixed replay test: it catches unintended changes in feel, which no theorem covers.
  `RulesFuzzTests` has given way to `RulesTests`, which plays the original's scoring beside the proved one and names the four differences (items 9, 13 and 30, and who wins a practice game).
- Every pull request that touches the kernel runs the proofs.

## Rules during the work

- A theorem that turns out false is a bug to fix or a weaker statement to agree with you. It is never quietly weakened.
- No `assume` or unproved axiom in the finished proofs; the build checks for them.
- The cushion bounce keeps its lookup tables (0.7° steps). Exact arithmetic would be more accurate but would alter nearly
  every shot, so T11 keeps today's bounce, bit for bit.
- Server and browser speed is measured before and after phase 2 and with the guards on.
