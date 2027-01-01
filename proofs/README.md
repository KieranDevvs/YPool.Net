# The proofs

Machine-checked proofs of the ball physics, the scoring and the rules around the game: the theorems T1 to T47 of
[the rules](../docs/game-rules.md). They hold for every legal table, strike, command and moment, not for samples.
A few things are only bounded, or lie outside this code: "What no theorem says" below lists them all.

**They are about the code in `src/Common/Pool/Kernel`.** The game runs on it: `PoolEngine` calls it for every strike, tick, aim and spot,
the server (`RoomTables`) for everything a player asks of a table, and the table's window (`PlayerControls`, `TableHands`) for the cue, the spin mark
and the ball in hand. No other code decides any of that.

## What is here

- `../src/Common/Pool/Kernel`: the physics, the rules, the controls and what each screen shows, in C#: static functions over plain structs, whole
  numbers only, bounded loops. Lines that start with `//@` are the contracts: what a function needs and what it promises.
- `../tools/YPool.ProofTranslator`: turns that C# into Dafny, the proof language. It refuses anything it doesn't know.
- `Kernel.dfy`: what the translator makes of the kernel. Don't edit it: change the C# and translate again.
- The other `.dfy` files: the proofs. The first lines of each say what it is for.
- `check.ps1`: checks everything.

Where a proof was slow, each fact in it is checked on its own: `//@ isolate` in the C# and `{:isolate_assertions}` in a proof ask for that. Without
it, some run out of time now and then.

## How to run them

They need the .NET 11 SDK and Dafny 4.11.0, which comes with its solver: the zip for your system from
<https://github.com/dafny-lang/dafny/releases/tag/v4.11.0>.

```powershell
./proofs/check.ps1 -Dafny C:\path\to\dafny\Dafny.exe
```

That translates the kernel again and compares it with `Kernel.dfy`, checks every proof, and looks for anything that is assumed rather than
proved. It takes about 20 minutes on 16 threads. `-Seeds 1,2,3` checks each proof with more than one starting point for the solver: a proof that
only holds with some is a brittle one. `-Only TheRack,Rail` checks just those files.

To change the kernel: edit the C#, run `./proofs/check.ps1 -Translate`, and mend what no longer proves. A theorem that turns out to be false is
a bug, or a rule to change on purpose.

## What is proved where

A contract is on the function itself, in the kernel.

| Rule | Where |
|---|---|
| T1 every tick ends, T2 no arithmetic accident | Every function in `Kernel.dfy`: each loop has a bound, each sum and index is shown to fit |
| T3 balls stay on the table, T4 no overlap | The contract of `Table.Tick`: `AllSane` and `AllApart`, before and after |
| T5 nothing passes through anything | `Passing`: `NoneIsCrossed` and the lemmas around it |
| T6 no teleports | `Movement.StepIsShort`; as a shot ends, `Settled.T13_ByHalfAPixel` |
| T7 speed is bounded | `TheStrikeBounds.T7_BoundedByTheStrike`, `Speed.FrictionAddsNone`, and the limit in `Friction.SoundVelocity` |
| T8 every shot stops | The contract of `WholeShot.Play` |
| T9 same input, same result | Every kernel function is a pure one |
| T10 pockets are exact | `Movement.CatchesExactly`, `Reports.InAPocketForGood` |
| T11 bounces | `Collisions.PairIsClose`, `TableContacts.EveryPair`; for cushions `SameAsFrozen` |
| T12 no energy from nothing | `Energy.PairsAddNone`, `Energy.EveryContact`, `CushionEnergy.CushionsAddNone` |
| T13 rest is rest | `LeftAlone.T13_LeftAlone`, `Movement.RestIsRest`, `Settled.T13_…` |
| T14 legal in, legal out | `NextShot.PutBackIsLegal`, `Placing.SpotHasRoom`, `RulesOfPlay.T14_…` |
| T15 what is reported is what happened | `Reports.TheLogIsTrue`, `CushionIsTrue`, `TheReportIsTrue`, `TheShot.T15_…`, `InStep.T15_…`, `TheBalls.T15_…` |
| T16 everyone sees the same | `WhatScreensShow.T16_…`, `RulesOfTheControls.T16_…`, `TheBalls.T16_…` |
| T17 the rail | The contracts of `Rail`, `Rail.EveryBallArrives`, `Rail.T17_…` |
| T18 to T28 turns and scoring | `RulesOfPlay`, `Fairness`, `InStep`; `WholeGame` and `Same…` show that the code follows them |
| T25 the start is fair | `TheRack`, `BreakDraw`, `RulesOfPlay.T25_…`, `RulesOfSeats.T25_…`, `InStep.T25_…`, `TheRoomsBalls.T25_NobodyKnows`, `WhatScreensShow.T25_…` |
| T29 the strike does what was aimed | `TheAim`, `Accuracy.LeavesAsAimed` |
| T30 friction and distance | `Accuracy.SlowsByTheFriction`, `Accuracy.GoesAsFarAsItsSpeed` |
| T31 the break's extra power | `TheBoost`, `SameAsFrozen` |
| T32 a refused move changes nothing | `RulesOfPlay.T32_…`, `RulesOfTheTable.Next` |
| T33 to T37, T40, T43, T46 around the game | `RulesOfTheTable`, `RulesOfEnding`, `RulesOfSeats`, `RulesOfTheRoom`, `WhateverHappens`, `WhatScreensShow` |
| T38 training | `RulesOfPlay.T38_…`, `RulesOfSeats.T38_…`, `WhateverHappens.T38_…` |
| T39 the table is the frozen one | `SameAsFrozen` (a copy of the formulas and tables as they were, in `Frozen.dfy`), with `T39_TickAndControls`; `TheRack` |
| T41 every contact counts | `Meeting`, `TableContacts`, `Passing`, `OneTouch.T41_…`, `TheTips` |
| T47 a ball is drawn where it is | `WhereBallsAreDrawn.T47_…`, and the contracts of `BallView` |
| T42 the server's code is the rules | `SameTable`, `SameRoom.T42_AnyTable`, and with the balls `TheRoomsBalls.T42_…` |
| T44 the controls are the player's own | `RulesOfTheControls`, `TheGrip`, `TheHand`, `TheMove` |
| T45 everyone is told | `RulesOfTheRoom.T45_…`, `WhatScreensShow.T45_…`, `WhateverHappens.T45_…` |
| The guards sleep in ordinary play | `GuardPairs.StillBy`, `GuardPaths.StaysGood`, `GuardSleeps.TickSleeps` |

## The numbers they promise

Lengths are in pixels, speeds in pixels a tick. A tick is 15 ms. "Each way" means along the table and across it, counted apart.

- T3: a ball is never more than 1/8 px behind a cushion.
- T4: two centres are never closer than 19.125 px, so two balls never overlap by more than 0.875 px. In ordinary play a step brings no pair
  closer than 20 px less 0.08 px, or than it was less 1/350 px.
- T5: on its way through a step a ball gets no further behind a cushion, except by up to 1/64 px round a cushion's very end. Two balls get at most
  1/16 px closer than they were as the step began, or than 20 px if they were further apart: so never closer than 19 1/16 px.
- T7: no ball is ever faster than 64 each way. And from the strike on, no ball is faster than what the strike gave, raised by what has happened since:
  - The strike gives the faster of the ball's speed and its roll (8.5 at the least), and 1.01 times its side spin.
  - A contact of two balls that both move can raise that 1.22 times. One with a ball at rest raises nothing.
  - The break's extra power can raise it 1.36 times at each contact it acts on.
  - A cushion adds 0.002, a pocket's jaw 0.13 % more, and a tick of friction 0.006.
  - A ball that has all but stopped can get a longer roll from the sliding formula: 2.42 times at most, in a tick in which its speed is under 0.11 and
    its roll lies within about 10 degrees of it. This is the original's formula, kept on purpose.

  This holds as long as it comes to 45 or less. In 1.1 million random shots it did to the end of 97 %, and no ball was ever over it. For the rest, only
  the 64 is left.
- T8: a shot is stopped after 4,096 ticks (61 s) whatever happens. No shot has come near it (the longest of 600,000 took 444 ticks), but that none can
  is not proved.
- T11: after two balls meet, each one's speed is the formula's to within 1/32 and 1/512 of the speed they met at, each way. This is for speeds under
  63 and without the break's extra power.
- T12: two balls keep at most 4/5 of their energy, plus 0.086 (px a tick) squared for rounding; the break's extra power is left out, as it adds on
  purpose. A cushion adds no speed but what the side spin gives, 1/600, and off a jaw 1/800 of the ball's speed.
- T13, T6: as a shot ends, balls that overlap by a hair are put apart. That moves a ball by half a pixel each way at most (the most seen: 0.023 px).
- T17: a potted ball lies in its place on the rail within 82 steps, and 41 more for each ball on its way, itself among them: 123 for a lone ball,
  738 for sixteen.
- T29: the tip that is sent lies on the line that the screen shows, to the last bit. The ball leaves straight away from it at the formula's speed, to
  within 1/67 and 1/256 of that speed, each way.
- T30: a ball that rolls goes straight: each tick is off its line by 1/128 px at most, each way. That can add up; the most seen was 0.6 px over 500
  ticks.
- T47: a tick is drawn in 256 parts at most. Each ball is then on the straight line from where it was to where it is, to within 1/65,536 px, each way.
- T41: two balls meet at 20 px between their centres, to within 1/16 px if they were apart as the step began, and only while they are closing. That
  one touch is one collision is proved within a tick; after it, friction and spin may push the same two together again, as the rule says. The theorem
  on a pocket's tips is about a ball that moves exactly along the cushion's line.
- A tick with more than 256 contacts leaves out the rest. The most seen in one tick was 31.

## What a guard does

Before a contact is worked out, the balls' new places are checked. If one would break T3 or T4, that ball keeps its last place and loses its speed; the
contact is then told to the rules but does nothing to the balls. Proved: a guard does nothing in a tick in which no two balls overlap by more than
0.156 px as it starts and no ball is far past a cushion (0.07 px, or 0.09 px at a jaw). In 600,000 random shots (104 million ticks) none ever acted.
That none can, in any shot at all, is not proved, not even for two balls alone.

## What no theorem says

- **Three limits are kept, but not shown to be out of reach:** the 61 seconds of T8, the 64 px a tick of T7 once what a shot has added up to is over
  45, and the guard. The numbers above say how far from them random shots stayed.
- **The frozen copy of the formulas has two small additions.** `Parted` takes off what rounding leaves two balls closing by after they collide (it
  acts in 1 contact of 4,850, by 0.003 px a tick at most), and `NotInto` does the same at a cushion (it never acted in 1.46 million bounces). T31 and
  T39 are about the frozen formulas with those two.
- **The controls** (T44) are proved against the rules, not against a frozen copy: only their numbers are.
- **T28** ("every game can still be won") is about shots that the rules allow. That a cue can always play such a shot is not shown.
- **What is not in the kernel**, and so not proved:
  - T16: that the server passes on every move and answers every one it refuses (the kernel says what the answer is), the delays, and the limit on how
    long a screen may still play out a shot that is over.
  - T35: that a player's table confirms a start by itself.
  - T40: that the rating changed is the one a player has at that moment.
  - T43: lost and quiet connections, logging in again, a table's description, the reason given for a decline, and that a description or reason is
    never cut.
  - T45: being told of a lost connection, who is in the room, ratings and records, the order and delay of news, and what small windows and phones
    leave out.
  - T46: pages that sleep and connections that are slow.
  - T47: that a window asks for the right moment, and draws each ball at the pixel it is told; and that a ball put somewhere is taken as put, not as
    rolled there. `DrawnBallTests` and `SmoothMotionTests` check those.

## How the proofs were tested

A proof of the wrong statement is worth nothing. So 80 changes that put fixed bugs back were made one at a time, and each makes a proof fail. Three
went unnoticed at first, and theorems were added for them. Of over 300 random mistakes since, the only ones that go unnoticed change nothing. The
proofs were also run from three starting points of the solver.

## What is still trusted

Dafny and its solver, the translator, and .NET itself. The translator was tested by turning `Kernel.dfy` back into C# and running every function
in it against the kernel: 21 million calls, no difference. The proofs say nothing about memory or speed, about sound or drawing (but for where each ball goes, T47), or about a
rule that nobody wrote down.
