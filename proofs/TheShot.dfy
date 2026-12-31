include "Kernel.dfy"
include "Reports.dfy"
include "BallSets.dfy"
include "InStep.dfy"
include "Movement.dfy"
// From the strike to the judge: whatever happens in a shot, what the rules are told of it is a shot the rules know (LegalShot in
// TheRules.dfy). The ball hit was on the table and isn't the one struck, what dropped was on the table, and if no ball was hit, only
// the struck one can have dropped.

// While no two balls have touched, nothing moves but the ball that was struck.
module OnlyTheStruck {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened WhatHappened
  import opened WhatIsReported
  import opened InStep
  import AtRest
  import BallSet
  import BallSets
  import Contacts
  import CushionTables
  import Friction
  import NoTeleports
  import PoolRules
  import Reports
  import Table
  import WholeShot

  ghost predicate Quiet(balls: Balls, struck: int) { forall i :: 0 <= i < Table.Count && i != struck ==> WholeShot.Still(balls[i]) }
  // A contact that the struck ball is in, or none.
  predicate IsIn(contact: Contact, struck: int) { contact.Kind == ContactKind.None || contact.Ball == struck || (contact.Kind == ContactKind.Ball && contact.Other == struck) }

  lemma PairLoop(balls: Balls, struck: int, number: int32, first: Meeting, best: Meeting, other: int32)
    requires Table.AllSane(balls) && Quiet(balls, struck) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= other <= number && 0 <= best.Time <= first.Time <= Unit && IsIn(best.Contact, struck)
    requires best == first || (1 <= best.Time <= first.Time && best.Contact.Kind == ContactKind.Ball && best.Contact.Ball == number && 0 <= best.Contact.Other < number && Table.IsInPlay(balls[best.Contact.Other]))
    ensures IsIn(Table.FirstPair_Loop1(balls, number, first, best, other).Contact, struck)
    decreases number - other
  {
    if other < number {
      if Table.IsInPlay(balls[other]) {
        var time := Table.TimeBetween(balls[number], balls[other]);
        if number != struck && other != struck { assert WholeShot.Still(balls[number]) && WholeShot.Still(balls[other]); assert time == Contacts.Never; }
        PairLoop(balls, struck, number, first, if time <= best.Time then Meeting(time, Contact(ContactKind.Ball, number, other)) else best, other + 1);
      } else { PairLoop(balls, struck, number, first, best, other + 1); }
    }
  }

  lemma CushionIn(balls: Balls, struck: int, number: int32, first: Meeting)
    requires Table.AllSane(balls) && Quiet(balls, struck) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= first.Time <= Unit && IsIn(first.Contact, struck)
    ensures IsIn(Table.FirstCushion(balls[number], number, first).Contact, struck)
  { if number != struck { assert WholeShot.Still(balls[number]); AtRest.NoCushion(balls[number], number, first); } else { hide Table.FirstCushion; } }

  lemma FirstLoop(balls: Balls, struck: int, left: int32, cushion: Meeting, pair: Meeting, ball: int32)
    requires Table.AllSane(balls) && Quiet(balls, struck) && 0 < left <= Unit && 0 <= ball <= Table.Count && IsIn(cushion.Contact, struck) && IsIn(pair.Contact, struck)
    requires 0 <= cushion.Time <= left && Table.SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= left && Table.SaneContact(balls, pair.Contact)
    ensures IsIn(Table.First_Loop1(balls, left, cushion, pair, ball).Contact, struck)
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      if Table.IsInPlay(balls[ball]) {
        CushionIn(balls, struck, ball, cushion);
        PairLoop(balls, struck, ball, pair, pair, 0);
        hide Table.FirstCushion;
        assert Table.FirstPair(balls, ball, pair) == Table.FirstPair_Loop1(balls, ball, pair, pair, 0);
        FirstLoop(balls, struck, left, Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair), ball + 1);
      } else { FirstLoop(balls, struck, left, cushion, pair, ball + 1); }
    }
  }
  // THE THEOREM: the first contact of all is the struck ball's.
  lemma T15_TheStruckBallsOwn(balls: Balls, struck: int, left: int32)
    requires Table.AllSane(balls) && Quiet(balls, struck) && 0 < left <= Unit
    ensures IsIn(Table.First(balls, left).Contact, struck)
  { FirstLoop(balls, struck, left, Meeting(left, Contact(ContactKind.None, 0, 0)), Meeting(left, Contact(ContactKind.None, 0, 0)), 0); }

  // Up to the contact: a ball that drops is in one of the six pockets, and a ball at rest stays as it is.
  lemma OnTheWay(balls: Balls, step: int32, i: int)
    requires WholeShot.Legal(balls) && 0 <= step <= Unit && 0 <= i < Table.Count
    ensures var after := Table.Guard(balls, Table.Move(balls, step)).1; (Drops(balls, after, i) ==> 0 <= after[i].Pocket < 6) && (WholeShot.Still(balls[i]) ==> WholeShot.Still(after[i]) && after[i].Pocket == balls[i].Pocket)
  {
    var moved := Table.Move(balls, step);
    GuardOnlyHolds(balls, moved);
    reveal AllKeptOrHeld;
    var after := Table.Guard(balls, moved).1;
    assert KeptOrHeld(balls[i], moved[i], after[i]) && moved[i] == Table.Gone(balls[i], step) by { hide Table.Guard, Table.Move; }
    NoTeleports.GoneIsShort(balls[i], step);
  }

  // The contact, if it isn't between two balls, moves only the ball it is of.
  lemma JustThatBall(balls: Balls, boost: Boost, contact: Contact, log: ContactLog, logged: int32, struck: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && Resolvable(contact) && Quiet(balls, struck) && IsIn(contact, struck)
    requires !(contact.Kind == ContactKind.Ball && Table.Stands(balls, contact))
    ensures Quiet(Table.Meet(balls, boost, contact, log, logged).0, struck)
  {
    if Table.Stands(balls, contact) {
      var after := Table.Resolve(balls, boost, contact).0;
      forall i | 0 <= i < Table.Count && i != struck ensures WholeShot.Still(after[i]) { assert after[i] == balls[i]; }
    }
  }
}

// What is true of a shot from the strike to its last tick: the balls, and what has been reported of them.
module TheShotSoFar {
  import opened TheyAgree = InStep
  import InStep
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened WhatHappened
  import opened WhatIsReported
  import opened TheShotsReport
  import opened OnlyTheStruck
  import BallSet
  import BallSets
  import Friction
  import PoolRules
  import Reports
  import Settling
  import Table
  import WholeShot

  // A ball that was on the table when the cue struck is there now, or was reported to drop, and lies in one of the six pockets.
  predicate Told1(table: bv32, ball: Ball, potted: bv32, i: int) requires 0 <= i < 32 { (Table.IsInPlay(ball) <==> BallSet.Has(table, i) && !BallSet.Has(potted, i)) && (BallSet.Has(potted, i) ==> BallSet.Has(table, i) && 0 <= ball.Pocket < 6) }
  opaque ghost predicate AllTold(table: bv32, balls: Balls, potted: bv32) { (forall i :: 0 <= i < Table.Count ==> Told1(table, balls[i], potted, i)) && forall i :: Table.Count <= i < 32 ==> !BallSet.Has(potted, i) }
  ghost predicate HitTold(table: bv32, balls: Balls, report: Report, struck: int)
  {
    if report.FirstHit < 0 then Quiet(balls, struck) && forall i :: 0 <= i < Table.Count && i != struck ==> !BallSet.Has(report.Potted, i)
    else report.FirstHit < Table.Count && BallSet.Has(table, report.FirstHit) && report.FirstHit != struck
  }
  ghost predicate SoFar(table: bv32, balls: Balls, report: Report, struck: int)
  { Reports.Sound(report) && AllTold(table, balls, report.Potted) && HitTold(table, balls, report, struck) && (BallSet.Has(report.Potted, 6) ==> report.EightPocket == balls[6].Pocket) }

  // ---- what drops in a step is told ----

  lemma DropsAreReal(before: Balls, after: Balls, from: nat) requires from <= Table.Count ensures Real(Dropped(before, after, from)) decreases Table.Count - from
  { if from < Table.Count { DropsAreReal(before, after, from + 1); } }

  lemma ToldOfDrops(report: Report, before: Balls, after: Balls, from: nat, struck: int32)
    requires from <= Table.Count && Reports.Sound(report)
    ensures Real(Dropped(before, after, from))
    ensures var now := Told(report, Dropped(before, after, from), struck); now.FirstHit == report.FirstHit && now.EightPocket == if from <= 6 && Drops(before, after, 6) then after[6].Pocket else report.EightPocket
    decreases Table.Count - from
  {
    DropsAreReal(before, after, from);
    if from < Table.Count {
      var rest := Dropped(before, after, from + 1);
      if Table.IsInPlay(before[from]) && !Table.IsInPlay(after[from]) {
        var one := Contact(ContactKind.Pocket, from, after[from].Pocket);
        assert Dropped(before, after, from) == [one] + rest;
        assert ([one] + rest)[1..] == rest;
        ToldOfDrops(Reports.WithOne(report, one, struck), before, after, from + 1, struck);
      } else {
        assert Dropped(before, after, from) == [] + rest == rest;
        ToldOfDrops(report, before, after, from + 1, struck);
      }
    }
  }

  // No number past 15 is ever told of.
  lemma NoneElse(report: Report, seen: seq<Contact>, struck: int32, i: int)
    requires Reports.Sound(report) && Real(seen) && Table.Count <= i < 32 && !BallSet.Has(report.Potted, i)
    ensures !BallSet.Has(Told(report, seen, struck).Potted, i)
    decreases |seen|
  {
    if seen != [] {
      var one := seen[0];
      if one.Kind == ContactKind.Pocket { BallSets.HasEither(report.Potted, BallSet.Only(one.Ball), i); BallSets.SetOnly(one.Ball); BallSets.SetHas(BallSet.Only(one.Ball), i); }
      NoneElse(Reports.WithOne(report, one, struck), seen[1..], struck, i);
    }
  }

  lemma AfterTheDrops(table: bv32, balls: Balls, after: Balls, report: Report, struck: int32)
    requires SoFar(table, balls, report, struck)
    requires forall i :: 0 <= i < Table.Count ==> StaysOut(balls, after, i) && (!Table.IsInPlay(balls[i]) ==> after[i] == balls[i]) && (Drops(balls, after, i) ==> 0 <= after[i].Pocket < 6) && (WholeShot.Still(balls[i]) ==> WholeShot.Still(after[i]) && after[i].Pocket == balls[i].Pocket)
    ensures Real(Dropped(balls, after, 0)) && SoFar(table, after, Told(report, Dropped(balls, after, 0), struck), struck)
  {
    var seen := Dropped(balls, after, 0);
    ToldOfDrops(report, balls, after, 0, struck);
    var now := Told(report, seen, struck);
    forall i | 0 <= i < Table.Count ensures BallSet.Has(now.Potted, i) <==> BallSet.Has(report.Potted, i) || Drops(balls, after, i) { PottedIsTrue(report, seen, struck, i); DroppedOnes(balls, after, 0, i); }
    assert AllTold(table, after, now.Potted) by {
      reveal AllTold;
      forall i | 0 <= i < Table.Count ensures Told1(table, after[i], now.Potted, i) { assert Told1(table, balls[i], report.Potted, i); }
      forall i | Table.Count <= i < 32 ensures !BallSet.Has(now.Potted, i) { NoneElse(report, seen, struck, i); }
    }
    if now.FirstHit < 0 { forall i | 0 <= i < Table.Count && i != struck ensures WholeShot.Still(after[i]) && !BallSet.Has(now.Potted, i) { assert WholeShot.Still(balls[i]); } }
  }

  // ---- the contact is told ----

  lemma AfterTheTouch(table: bv32, balls: Balls, boost: Boost, contact: Contact, log: ContactLog, logged: int32, report: Report, struck: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && Resolvable(contact) && SoFar(table, balls, report, struck) && (report.FirstHit < 0 ==> IsIn(contact, struck))
    ensures Real(ContactLogged(balls, contact)) && SoFar(table, Table.Meet(balls, boost, contact, log, logged).0, Told(report, ContactLogged(balls, contact), struck), struck)
  {
    var after := Table.Meet(balls, boost, contact, log, logged).0;
    var seen := ContactLogged(balls, contact);
    var now := Told(report, seen, struck);
    MeetMovesNone(balls, boost, contact, log, logged);
    ToldOfTouch(balls, contact, report, struck);
    assert now.Potted == report.Potted && now.EightPocket == report.EightPocket;
    assert AllTold(table, after, now.Potted) by { reveal AllTold; forall i | 0 <= i < Table.Count ensures Told1(table, after[i], now.Potted, i) { assert Told1(table, balls[i], report.Potted, i); } }
    if report.FirstHit < 0 {
      if Table.Stands(balls, contact) && contact.Kind == ContactKind.Ball { reveal AllTold; assert Told1(table, balls[contact.Ball], report.Potted, contact.Ball) && Told1(table, balls[contact.Other], report.Potted, contact.Other); }
      else { JustThatBall(balls, boost, contact, log, logged, struck); }
    }
  }

  lemma ToldOfTouch(balls: Balls, contact: Contact, report: Report, struck: int32)
    requires Resolvable(contact) && Reports.Sound(report)
    ensures Real(ContactLogged(balls, contact)) && Told(report, ContactLogged(balls, contact), struck) == if Table.Stands(balls, contact) then Reports.WithOne(report, contact, struck) else report
  { var seen := ContactLogged(balls, contact); if Table.Stands(balls, contact) { assert seen == [contact] && seen[1..] == []; assert Told(Reports.WithOne(report, contact, struck), [], struck) == Reports.WithOne(report, contact, struck); } }

  // One that the guard stood in for, which moves nothing, is told all the same.
  lemma AfterATouchNotTaken(table: bv32, balls: Balls, contact: Contact, report: Report, struck: int32)
    requires Resolvable(contact) && SoFar(table, balls, report, struck) && (report.FirstHit < 0 ==> IsIn(contact, struck))
    ensures Real(ContactLogged(balls, contact)) && SoFar(table, balls, Told(report, ContactLogged(balls, contact), struck), struck)
  {
    ToldOfTouch(balls, contact, report, struck);
    if report.FirstHit < 0 && Table.Stands(balls, contact) && contact.Kind == ContactKind.Ball { reveal AllTold; assert Told1(table, balls[contact.Ball], report.Potted, contact.Ball) && Told1(table, balls[contact.Other], report.Potted, contact.Other); }
  }

  // ---- a step, a tick, and the end ----

  lemma AfterAStep(table: bv32, balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, report: Report, struck: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit && SoFar(table, balls, report, struck)
    ensures Real(StepLog(balls, left)) && SoFar(table, Table.Step(balls, boost, log, logged, left).1, Told(report, StepLog(balls, left), struck), struck)
  {
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    var (next, count) := Table.LogPotted(balls, after, log, logged);
    FirstIsResolvable(balls, left);
    StepLogUnfolds(balls, left);
    StepUnfolds(balls, boost, log, logged, left);
    NoneComesBack(balls, first.Time, after);
    forall i | 0 <= i < Table.Count ensures (Drops(balls, after, i) ==> 0 <= after[i].Pocket < 6) && (WholeShot.Still(balls[i]) ==> WholeShot.Still(after[i]) && after[i].Pocket == balls[i].Pocket) { OnTheWay(balls, first.Time, i); }
    if report.FirstHit < 0 { T15_TheStruckBallsOwn(balls, struck, left); }
    hide Table.First, Table.Guard, Table.Move, Table.LogPotted, Table.Meet, Table.Step, StepLog, ContactLogged, SoFar;
    AfterTheDrops(table, balls, after, report, struck) by { reveal SoFar; }
    var dropped := Dropped(balls, after, 0);
    var now := Told(report, dropped, struck);
    assert now.FirstHit < 0 ==> report.FirstHit < 0 by { ToldOfDrops(report, balls, after, 0, struck); }
    if held { AfterATouchNotTaken(table, after, first.Contact, now, struck); } else { AfterTheTouch(table, after, boost, first.Contact, next, count, now, struck); }
    ToldInTurn(report, dropped, ContactLogged(after, first.Contact), struck);
  }

  lemma AfterFriction(table: bv32, balls: Balls, report: Report, struck: int32)
    requires WholeShot.Legal(balls) && SoFar(table, balls, report, struck)
    ensures SoFar(table, Table.Slow(balls), report, struck)
  {
    var after := Table.Slow(balls);
    forall i | 0 <= i < Table.Count ensures after[i].Pocket == balls[i].Pocket && (WholeShot.Still(balls[i]) ==> WholeShot.Still(after[i])) { assert after[i] == Table.Slowed(balls[i]); }
    SamePockets(table, balls, after, report, struck);
  }
  lemma SamePockets(table: bv32, balls: Balls, after: Balls, report: Report, struck: int32)
    requires SoFar(table, balls, report, struck) && forall i :: 0 <= i < Table.Count ==> after[i].Pocket == balls[i].Pocket && (WholeShot.Still(balls[i]) ==> WholeShot.Still(after[i]))
    ensures SoFar(table, after, report, struck)
  { reveal AllTold; forall i | 0 <= i < Table.Count ensures Told1(table, after[i], report.Potted, i) { assert Told1(table, balls[i], report.Potted, i); } }

  lemma {:isolate_assertions} AfterTheSteps(table: bv32, balls: Balls, boost: Boost, blank: ContactLog, log: ContactLog, logged: int32, left: int32, steps: int32, report: Report, struck: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && SoFar(table, balls, report, struck)
    ensures Real(TickLog(balls, boost, blank, left, steps)) && SoFar(table, Table.Tick_Loop1(balls, boost, log, logged, left, steps).0, Told(report, TickLog(balls, boost, blank, left, steps), struck), struck)
    decreases Table.MostContacts - steps
  {
    assert Reports.Sound(report);
    hide SoFar, Table.Step, StepLog;
    if steps < Table.MostContacts && left > 0 {
      var (rest, after, next, now, count) := Table.Step(balls, boost, log, logged, left);
      AfterAStep(table, balls, boost, log, logged, left, report, struck);
      StepIgnoresLog(balls, boost, log, blank, logged, 0, left);
      var here := StepLog(balls, left);
      var told := Told(report, here, struck);
      AfterTheSteps(table, after, next, blank, now, count, rest, steps + 1, told, struck);
      var tail := TickLog(after, next, blank, rest, steps + 1);
      assert TickLog(balls, boost, blank, left, steps) == here + tail;
      assert Real(here) && Real(tail);
      ToldInTurn(report, here, tail, struck);
      assert Table.Tick_Loop1(balls, boost, log, logged, left, steps).0 == Table.Tick_Loop1(after, next, now, count, rest, steps + 1).0;
    } else {
      AfterFriction(table, balls, report, struck);
      assert TickLog(balls, boost, blank, left, steps) == [];
      assert Told(report, [], struck) == report;
    }
  }

  // THE THEOREM: it stays true, tick by tick, of the balls and the report the server keeps.
  lemma T15_StaysTrue(table: bv32, balls: Balls, boost: Boost, log: ContactLog, tick: int32, report: Report, struck: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && SoFar(table, balls, report, struck)
    ensures var (_, after, _, now, count) := WholeShot.Next(balls, boost, log, 0, tick); Table.Real(now, count) && SoFar(table, after, Reports.With(report, now, count, struck), struck)
  {
    var (_, after, _, now, count) := WholeShot.Next(balls, boost, log, 0, tick);
    var (ticked, power, next, total) := Table.Tick(balls, boost, log, 0);
    NoneIsReal(log);
    TheLogIsTrue(balls, boost, log);
    var seen := TickLog(balls, boost, log, Unit, 0);
    NextIsATick(balls, boost, log, tick);
    AfterTheSteps(table, balls, boost, log, log, 0, Unit, 0, report, struck);
    var told := Told(report, seen, struck);
    assert ticked == Table.Tick_Loop1(balls, boost, log, 0, Unit, 0).0 by { hide Table.Tick_Loop1; }
    assert Reports.With(report, now, count, struck) == told by {
      hide *; reveal Reports.With, Reports.Sound, Table.LogSize, Table.IsReal;
      AllReal(now, count);
      WithIsTold(report, now, count, struck, 0);
      assert now[0..count] == now[..count];
    }
    var stopped := WholeShot.Stop(ticked);
    forall i | 0 <= i < Table.Count ensures stopped[i].Pocket == ticked[i].Pocket && Settling.Settle(stopped)[i].Pocket == ticked[i].Pocket { StopKeeps(ticked, i); SettleKeeps(stopped, i); }
    if after != ticked { assert after == Settling.Settle(stopped) && WholeShot.AllStill(after) by { hide Table.Tick, Settling.Settle, WholeShot.Stop, WholeShot.AnyGoing, SoFar, WholeShot.Legal; } SamePockets(table, ticked, after, told, struck) by { hide Settling.Settle, WholeShot.Stop; } }
  }

  // THE THEOREM: it is true as the cue strikes.
  lemma T15_TrueAtFirst(balls: Balls, game: RulesState, number: int32, tip: Vec, offset: Vec)
    requires WholeShot.Legal(balls) && WholeShot.AllStill(balls) && TheyAgree.Agree(balls, game) && 0 <= number < Table.Count && Strike.IsLegal(tip, offset)
    ensures SoFar(game.OnTable, WholeShot.Begin(balls, number, tip, offset), Reports.Nothing(), number)
  {
    var after := WholeShot.Begin(balls, number, tip, offset);
    reveal AllTold;
    forall i | 0 <= i < 32 ensures !BallSet.Has(BallSet.None, i) { BallSets.HasNone(i); }
    forall i | 0 <= i < Table.Count ensures Told1(game.OnTable, after[i], 0, i) { assert after[i].Pocket == balls[i].Pocket; }
  }
  import Strike
}
