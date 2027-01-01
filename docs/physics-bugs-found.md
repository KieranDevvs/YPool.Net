# Bugs found while proving the game

Writing down [the rules](game-rules.md) and proving them turned up these, in the original game, in this version of it and in the server. All are fixed
unless the entry says otherwise. The rules, the proofs and some tests refer to them by number ("item 48"), so a number is never reused.

What changed for players is in [divergences.md](divergences.md). The full reports, with how each was reproduced, are in this repository's history:
`docs/physics-verification-plan.md` as of commit `fc0279a`.

## Left as they are

| # | What | Why |
|---|---|---|
| 19 | The break's extra power can act again on a second shot, if the pack barely moved | A design choice |
| 34 | The break's extra power lasts the whole shot, so a slow ball can still get it seconds later | A design choice |
| 78 | With backspin, about 1 pull in 60 stops well short of the pulls just softer and just harder | Part of the cue spin, which is frozen (T31) |
| 115 | A ball that has all but stopped can get a jolt of roll, 2.42 times at most | Part of the cue spin; T7 counts it |
| 73 | "Instant messages from friends only" blocks everybody, as there is no list of friends | Open. The rest of this item, dead links and buttons, is fixed |

## The balls

| # | What went wrong |
|---|---|
| 1 | The aimer's hint could move the cue ball, by up to 403 px, and steered it as it rolled |
| 2 | Pushing two overlapping balls apart never ended if one lay exactly in the middle of the table |
| 3 | The server played any strike it was sent, even one 17 times as fast as a full break |
| 4 | A ball about to stop could "hit" one across the table: a time too long for its number wrapped round |
| 5 | Not a bug: the break's extra power had to be counted in the limits on speed (T7, T8) |
| 6 | A re-spotted ball could land above the top cushion, where nobody could hit it |
| 7 | The ball reported as hit first could be the wrong one, in 3.6% of 9-ball breaks |
| 32 | A graze could stop a ball dead: one touch was taken for dozens of collisions |
| 33 | A ball rolled gently at a corner pocket could stop inside its reach and stay up |
| 35 | A ball could pass the tip of a cushion at a pocket without bouncing |
| 40 | Soft shots aimed at a ball rolled about a fifth short |
| 41 | A ball already in a pocket's reach could still touch another |
| 42 | A slow, sliding ball could crawl for minutes. Its fix is the one agreed exception to the frozen spin |
| 43 | Balls packed against a cushion could end up overlapping when struck |
| 47 | Packed balls could still be nudged after the shot was said to be over |
| 50 | A second bounce off a cushion in one tick could be lost |
| 51 | A ball that stopped just inside a pocket's reach stayed up |
| 89 | A ball rolling along a long cushion could bounce off the side pocket's jaw |
| 91 | The softest contacts weren't reported, so a fair shot was a foul |
| 114 | Two touching balls that closed very slowly sank into each other |

## Aiming, the cue and the spin mark

| # | What went wrong |
|---|---|
| 39 | Shots didn't leave quite along the line shown: the cue's tip was cut to whole pixels. The break's random power had never acted either |
| 45 | The spin mark could jump back to an earlier place |
| 46 | The cue could shoot when nobody had pulled it, or move a ball that was only clicked |
| 48 | The controls lost track of fingers and keys: one finger moved what another held, and a key went on turning the cue after it was let go |
| 52 | The other player could see an aim nobody was making |
| 53 | The other screens drew the pull one message late |
| 66 | There was no aiming help with the cue ball in a pocket's mouth |
| 74 | Turning the cue after a shot with the space bar spoiled the break on the shooter's own screen |
| 75 | The aim could look straight through a ball, met exactly at the end of a search step |
| 79 | The cue could shrink to nothing, with nothing to take hold of |
| 80 | Holding an arrow key wiped a pull made with the mouse |
| 90 | There was no aiming help at a ball in a pocket's mouth |
| 92 | The aim looked through a ball that the cue ball was touching |
| 95 | In training the aim could crash after a soft shot |
| 100 | The first cue at a table had no length until somebody moved it |
| 103 | On a phone with small windows on, there was no spin mark |

## Turns, scoring and the clock

| # | What went wrong |
|---|---|
| 8 | The server accepted moves it should refuse: another player's time-out, any ball, a pocket that doesn't exist |
| 9 | One 8-ball foul kept the turn, with ball in hand |
| 10 | A finished game, or one not yet begun, still accepted a shot |
| 11 | Each table judged the 9-ball break by a rack it had shuffled itself |
| 13 | In 8-ball, hitting the 8 first wasn't a foul if one's own last ball dropped on that shot |
| 14 | Choosing a group had no time limit |
| 17 | The clock ran only in the shooter's client, so it stopped when they left |
| 20 | The same seat always broke first at a new table |
| 24 | The 9-ball rack was shuffled once per table, not for each game |
| 30 | An 8-ball game could become impossible to win |
| 54 | Some 9-ball breaks always won, as the rack was the same to the last bit |
| 64 | A whole 8-ball win could be played again every game |
| 65 | A shot that arrived late could count in a later turn |
| 93 | A boosted break pulled exactly 1 px wasn't varied, and a full one could go past full power |

## What each screen shows

| # | What went wrong |
|---|---|
| 12 | Joining during a shot could leave a player with a different game |
| 15 | A refused strike left the shooter's table different from everyone else's |
| 23 | A player who came back while choosing a group was never asked |
| 29 | Newcomers weren't told that a table was protected, or who had pressed Start |
| 31 | Nothing said that forfeits were off at a table |
| 36 | A joiner's balls were in another order, so the rail and some shots differed |
| 37 | The shooter's own screen could show the wrong winner |
| 49 | Questions and messages outlived their game, and then counted for the next |
| 56 | Nothing showed who was ready, or what the game was waiting for |
| 57 | Someone who had dropped out stayed on the list |
| 61 | Practice tables didn't say which game they were |
| 67 | A screen that had been replaced, or cut off, still looked connected |
| 70 | Leaving one of two tables hid the other |
| 94 | A shot that arrived late was cut short by its result |
| 96 | Two status lines were wrong, one of them a name with an X after it |
| 97 | Some messages didn't say which table they meant |
| 101 | Only the player who might end the game alone was told so |
| 104 | Long descriptions were cut off |
| 108 | Many texts in other languages were wrong or cut short |
| 109 | Two messages said what wasn't so |
| 112 | On a phone, a cancelled game ended without a word |
| 113 | Long names were cut off, so two players could look the same |
| 124 | A potted ball flashed across the table for a frame or two |
| 125 | Whoever came to a running game saw no balls until they moved |

## Starting, leaving and ending a game

| # | What went wrong |
|---|---|
| 16 | Anyone at the table, watchers too, could end a rated game |
| 18 | A press on Start outlived the player, so a game could begin against someone who never agreed |
| 21 | Someone else could take a player's seat and lose their rated game for them |
| 22 | Closing the client escaped the loss |
| 26 | Agreeing to a cancel threw the one who agreed off the table |
| 27 | The offer to forfeit came only once, and never at unrated tables |
| 38 | Leaving just as the other player pressed Start still bound you to the game |
| 44 | Whoever came back to a rated game had lost their buttons, and several ways out didn't ask first |
| 60 | The offer to forfeit could come while the balls rolled, and never closed |
| 72 | A player who was away never heard how their game had ended |
| 83 | A new request to cancel didn't wait for the answer to the last |
| 99 | After "Never Mind", Quit stopped working |
| 110 | A changed client could ask for the game to be saved, which was never possible |

## The room, invitations and boots

| # | What went wrong |
|---|---|
| 25 | An invited player couldn't sit: joining had used up the invitation |
| 28 | A boot didn't empty the seat |
| 58 | An invitation outlived its table, and led to the next one with that number |
| 59 | Coming back forgot "decline all invitations" and the ignored names |
| 62 | An invitation or a boot could go to the wrong one of "bob" and "Bob" |
| 63 | Play Now complained about every table it couldn't use |
| 69 | Watch and Join were offered where they would be refused |
| 71 | A boot reached people who had never been at the table, any number of times |
| 76 | The host didn't hear of every invitation declined |
| 77 | A refused seat, and other refusals, came without a word |
| 84 | Hosts could boot or invite themselves |
| 85 | Inviting a name that isn't there did nothing, without a word |
| 86 | The boot and invitation windows went out of date |
| 87 | Un-ignoring someone could fail |
| 88 | A shot timer of 0, or letters, opened a table without a timer |
| 102 | 9-ball couldn't be chosen in 19 of the 50 languages |
| 105 | `follow` in the address acted again after every reconnect |
| 107 | Create Table stayed on offer in a full room |

## Connections, sign-ins and the server

| # | What went wrong |
|---|---|
| 55 | A dead connection could go unnoticed, by the server and by the player |
| 68 | The client tried to reconnect only once |
| 81 | A sign-in could run out in the middle of a game |
| 82 | After one refused sign-in, a screen never reconnected again |
| 106 | Setting the server's clock back could get a busy player banned |
| 111 | A page from before an update wasn't told why it couldn't connect |
| 116 | A new, short ban or mute replaced a longer one |
| 117 | Many requests had no limit |
| 118 | An admin's ban or mute only reached a player in the same room |
| 119 | The router's port forwarding wasn't tried again after a failure |
| 120 | A chat message could be 65,535 bytes long |
| 121 | The list of ignored names had no limit |
| 122 | Results and boots that nobody came back for stayed in memory |
| 123 | The game loop could crash as a test ended |
| 126 | In a small browser window, a click could land beside what it was meant for |
| 127 | The server sometimes took three seconds longer to close than it should |
| 128 | One computer could open any number of connections |
| 129 | Passwords could be guessed at without limit |

98 was a list of documents and tests to change along with the fixes.
