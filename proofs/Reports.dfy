include "Kernel.dfy"
include "BallSets.dfy"

// T15: what a tick logs is exactly what happened in it, in order, and nothing is left out.
// T10, its second half: a ball in a pocket stays there, and touches nothing.

module WhatHappened {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Contacts
  import CushionTables
  import Cushions
  import Friction
  import Table
  import TableArea

  ghost predicate SaneMove(before: Balls, after: Balls) { Table.AllSane(before) && Table.AllApart(before) && forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i]) }

  // The guards change nothing but a ball on the table, and that they only put back and stop.
  predicate KeptOrHeld(before: Ball, after: Ball, now: Ball) requires Table.SaneBall(before) { now == after || (Table.IsInPlay(after) && now == Table.Held(before)) }
  opaque ghost predicate AllKeptOrHeld(before: Balls, after: Balls, now: Balls) requires Table.AllSane(before) { forall i :: 0 <= i < Table.Count ==> KeptOrHeld(before[i], after[i], now[i]) }

  lemma BadLoop(before: Balls, moved: Balls, after: Balls, held: bool, ball: int32)
    requires SaneMove(before, after) && 0 <= ball <= Table.Count && AllKeptOrHeld(before, moved, after)
    requires !held ==> forall i :: 0 <= i < ball ==> Table.Settled(before, after, i)
    ensures AllKeptOrHeld(before, moved, Table.HoldBad_Loop1(before, after, held, ball).1)
    decreases Table.Count - ball
  {
    reveal AllKeptOrHeld;
    if ball < Table.Count {
      assert Table.MovedBall(before[ball], after[ball]) && KeptOrHeld(before[ball], moved[ball], after[ball]);
      assert forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i]) && Cushions.Placed(after[i].Place);
      if !Table.Stayed(before[ball], after[ball]) && !Table.IsFine(after, ball) {
        var next := after[ball := Table.Held(before[ball])];
        forall i | 0 <= i < Table.Count ensures KeptOrHeld(before[i], moved[i], next[i]) { assert KeptOrHeld(before[i], moved[i], after[i]); }
        forall i | 0 <= i < Table.Count ensures Table.MovedBall(before[i], next[i]) { assert Table.MovedBall(before[i], after[i]); assert Table.SaneBall(before[i]); }
        BadLoop(before, moved, next, true, ball + 1);
      } else {
        if !held { assert Table.Settled(before, after, ball as int); }
        BadLoop(before, moved, after, held, ball + 1);
      }
    }
  }

  lemma BadKeeps(before: Balls, moved: Balls, after: Balls)
    requires SaneMove(before, after) && AllKeptOrHeld(before, moved, after)
    ensures AllKeptOrHeld(before, moved, Table.HoldBad(before, after).1)
  { BadLoop(before, moved, after, false, 0); }

  lemma HeldAll(before: Balls, moved: Balls, after: Balls, held: Balls)
    requires Table.AllSane(before) && AllKeptOrHeld(before, moved, after) && (forall i :: 0 <= i < Table.Count ==> Table.HeldOrPotted(before[i], after[i], held[i]))
    ensures AllKeptOrHeld(before, moved, held)
  {
    reveal AllKeptOrHeld;
    forall i | 0 <= i < Table.Count ensures KeptOrHeld(before[i], moved[i], held[i]) {
      assert KeptOrHeld(before[i], moved[i], after[i]) && Table.HeldOrPotted(before[i], after[i], held[i]);
    }
  }

  lemma AllIsEach(before: Balls, after: Balls) requires SaneMove(before, after) ensures Table.HoldAll(before, after) == Table.EachHeld(before, after)
  {
    var each := Table.EachHeld(before, after);
    hide *;
    reveal Table.HoldAll;
  }

  lemma {:isolate_assertions} AllLoop(before: Balls, moved: Balls, after: Balls)
    requires SaneMove(before, after) && AllKeptOrHeld(before, moved, after)
    ensures AllKeptOrHeld(before, moved, Table.HoldAll(before, after))
  {
    AllIsEach(before, after);
    HeldAll(before, moved, after, Table.EachHeld(before, after));
  }

  lemma GuardLoop(before: Balls, moved: Balls, after: Balls, held: bool, round: int32)
    requires SaneMove(before, after) && 0 <= round <= Table.Count && AllKeptOrHeld(before, moved, after)
    ensures AllKeptOrHeld(before, moved, Table.Guard_Loop1(before, after, held, round).1)
    decreases Table.Count - round
  {
    if round < Table.Count {
      BadKeeps(before, moved, after);
      var (bad, next) := Table.HoldBad(before, after);
      assert SaneMove(before, next);
      if bad { GuardLoop(before, moved, next, true, round + 1); }
      GuardUnfolds(before, after, held, round);
    } else { AllLoop(before, moved, after); GuardUnfolds(before, after, held, round); }
  }

  lemma GuardUnfolds(before: Balls, after: Balls, held: bool, round: int32)
    requires SaneMove(before, after) && 0 <= round <= Table.Count
    ensures round < Table.Count ==> var (bad, next) := Table.HoldBad(before, after); Table.Guard_Loop1(before, after, held, round) == if bad then Table.Guard_Loop1(before, next, true, round + 1) else (held, next)
    ensures round == Table.Count ==> Table.Guard_Loop1(before, after, held, round) == (true, Table.HoldAll(before, after))
  {}

  lemma GuardOnlyHolds(before: Balls, after: Balls)
    requires SaneMove(before, after)
    ensures AllKeptOrHeld(before, after, Table.Guard(before, after).1)
  {
    reveal AllKeptOrHeld;
    forall i | 0 <= i < Table.Count ensures KeptOrHeld(before[i], after[i], after[i]) { assert Table.SaneBall(before[i]); }
    GuardLoop(before, after, after, false, 0);
  }

  // What dropped between two tables, in the balls' order, from number `ball` on.
  ghost function Dropped(before: Balls, after: Balls, ball: nat): seq<Contact>
    requires ball <= Table.Count
    decreases Table.Count - ball
  {
    if ball == Table.Count then [] else
    (if Table.IsInPlay(before[ball]) && !Table.IsInPlay(after[ball]) then [Contact(ContactKind.Pocket, ball, after[ball].Pocket)] else []) + Dropped(before, after, ball + 1)
  }

  // How many balls are on the table, from number `ball` on.
  function OnTable(balls: Balls, ball: nat): (result: nat)
    requires ball <= Table.Count
    ensures result <= Table.Count - ball
    decreases Table.Count - ball
  { if ball == Table.Count then 0 else (if Table.IsInPlay(balls[ball]) then 1 else 0) + OnTable(balls, ball + 1) }

  lemma DroppedAreGone(before: Balls, after: Balls, ball: nat)
    requires ball <= Table.Count && (forall i :: 0 <= i < Table.Count ==> Table.IsInPlay(after[i]) ==> Table.IsInPlay(before[i]))
    ensures |Dropped(before, after, ball)| + OnTable(after, ball) == OnTable(before, ball)
    decreases Table.Count - ball
  {
    if ball < Table.Count { DroppedAreGone(before, after, ball + 1); }
  }

  lemma PottedLoop(before: Balls, after: Balls, log: ContactLog, logged: int32, ball: int32)
    requires Table.AllSane(before) && Table.AllSane(after) && 0 <= ball <= Table.Count && 0 <= logged && logged as int + |Dropped(before, after, ball as int)| <= Table.LogSize
    ensures var (now, count) := Table.LogPotted_Loop1(before, after, log, logged, ball);
      count as int == logged as int + |Dropped(before, after, ball as int)| && now[..count] == log[..logged] + Dropped(before, after, ball as int)
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      if Table.IsInPlay(before[ball]) && !Table.IsInPlay(after[ball]) {
        var one := Contact(ContactKind.Pocket, ball, after[ball].Pocket);
        var next: ContactLog := log[logged as int := one];
        assert Table.Log(one, log, logged) == (next, logged + 1);
        assert next[..logged + 1] == log[..logged] + [one];
        PottedLoop(before, after, next, logged + 1, ball + 1);
      } else { PottedLoop(before, after, log, logged, ball + 1); }
    }
  }

  lemma Appended(log: ContactLog, count: int, one: Contact)
    requires 0 <= count < Table.LogSize
    ensures log[count := one][..count + 1] == log[..count] + [one]
  {}

  // What a step does, and what it logs: each ball that drops, then the contact it ends with, also if the guard stood in for it.
  ghost function {:isolate_assertions} StepLog(balls: Balls, left: int32): seq<Contact>
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit
  {
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    Dropped(balls, after, 0) + if Table.Stands(after, first.Contact) then [first.Contact] else []
  }

  // Its first half: what dropped.
  lemma LogsDropped(balls: Balls, step: int32, after: Balls, log: ContactLog, logged: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= step <= Unit && after == Table.Guard(balls, Table.Move(balls, step)).1
    requires 0 <= logged && logged as int + OnTable(balls, 0) + 1 <= Table.LogSize
    ensures var dropped := Dropped(balls, after, 0); var (next, count) := Table.LogPotted(balls, after, log, logged);
      count as int == logged as int + |dropped| && next[..count] == log[..logged] + dropped && |dropped| + OnTable(after, 0) == OnTable(balls, 0) && count < Table.LogSize
  {
    NoneComesBack(balls, step, after);
    DroppedAreGone(balls, after, 0);
    PottedLoop(balls, after, log, logged, 0);
  }

  // Its second: the contact.
  lemma LogsContact(balls: Balls, boost: Boost, contact: Contact, log: ContactLog, logged: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged < Table.LogSize && Resolvable(contact)
    ensures var one := ContactLogged(balls, contact); var (after, _, now, total) := Table.Meet(balls, boost, contact, log, logged);
      total as int == logged as int + |one| && now[..total] == log[..logged] + one && OnTable(after, 0) == OnTable(balls, 0)
  {
    var after := Table.Meet(balls, boost, contact, log, logged).0;
    MeetMovesNone(balls, boost, contact, log, logged);
    SameOnTable(balls, after, 0);
    if Table.Stands(balls, contact) { Appended(log, logged as int, contact); }
  }
  // The same when the guard stood in for it.
  lemma LogsNoted(balls: Balls, contact: Contact, log: ContactLog, logged: int32)
    requires 0 <= logged < Table.LogSize && Resolvable(contact)
    ensures var one := ContactLogged(balls, contact); var (now, total) := Table.Note(balls, contact, log, logged); total as int == logged as int + |one| && now[..total] == log[..logged] + one
  { if Table.Stands(balls, contact) { Appended(log, logged as int, contact); } }

  // What the first contact always is.
  ghost predicate Resolvable(contact: Contact) {
    contact.Kind != ContactKind.Pocket && (contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Table.Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball))
  }
  lemma FirstIsResolvable(balls: Balls, left: int32) requires Table.AllSane(balls) && 0 < left <= Unit ensures Resolvable(Table.First(balls, left).Contact)
  { assert Table.SaneContact(balls, Table.First(balls, left).Contact); }

  ghost function ContactLogged(balls: Balls, contact: Contact): seq<Contact> requires Resolvable(contact) { if Table.Stands(balls, contact) then [contact] else [] }

  lemma StepLogUnfolds(balls: Balls, left: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit && Resolvable(Table.First(balls, left).Contact)
    ensures var first := Table.First(balls, left); var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
      StepLog(balls, left) == Dropped(balls, after, 0) + ContactLogged(after, first.Contact)
  {}

  lemma {:isolate_assertions} StepLogs(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit
    requires 0 <= logged && logged as int + OnTable(balls, 0) + 1 <= Table.LogSize
    ensures var (rest, after, _, now, count) := Table.Step(balls, boost, log, logged, left);
      count as int == logged as int + |StepLog(balls, left)| && now[..count] == log[..logged] + StepLog(balls, left)
      && |StepLog(balls, left)| + OnTable(after, 0) <= OnTable(balls, 0) + 1
  {
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    FirstIsResolvable(balls, left);
    LogsDropped(balls, first.Time, after, log, logged);
    var (next, count) := Table.LogPotted(balls, after, log, logged);
    var dropped := Dropped(balls, after, 0);
    if held { LogsNoted(after, first.Contact, next, count); } else { LogsContact(after, boost, first.Contact, next, count); }
    Joined(log[..logged], dropped, ContactLogged(after, first.Contact));
    StepLogUnfolds(balls, left);
    StepUnfolds(balls, boost, log, logged, left);
  }

  // A step in its two cases: its balls and power, then its log.
  lemma {:isolate_assertions} StepUnfolds(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && 0 <= logged <= Table.LogSize
    ensures var first := Table.First(balls, left); var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time)); var (next, count) := Table.LogPotted(balls, after, log, logged);
      if held then var (now, total) := Table.Note(after, first.Contact, next, count); Table.Step(balls, boost, log, logged, left) == (left - first.Time, after, boost, now, total)
      else var (last, power, now, total) := Table.Meet(after, boost, first.Contact, next, count); Table.Step(balls, boost, log, logged, left) == (left - first.Time, last, power, now, total)
  {
    var first := Table.First(balls, left);
    var moved := Table.Move(balls, first.Time);
    var (held, after) := Table.Guard(balls, moved);
    var (next, count) := Table.LogPotted(balls, after, log, logged);
    FirstIsResolvable(balls, left);
    hide *;
    reveal Table.Step, Sub32;
  }

  lemma NoneComesBack(balls: Balls, step: int32, after: Balls)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= step <= Unit && after == Table.Guard(balls, Table.Move(balls, step)).1
    ensures forall i :: 0 <= i < Table.Count && Table.IsInPlay(after[i]) ==> Table.IsInPlay(balls[i])
    ensures forall i :: 0 <= i < Table.Count && !Table.IsInPlay(balls[i]) ==> after[i] == balls[i]
  {
    var moved := Table.Move(balls, step);
    GuardOnlyHolds(balls, moved);
    reveal AllKeptOrHeld;
    forall i | 0 <= i < Table.Count ensures (Table.IsInPlay(after[i]) ==> Table.IsInPlay(balls[i])) && (!Table.IsInPlay(balls[i]) ==> after[i] == balls[i]) {
      assert KeptOrHeld(balls[i], moved[i], after[i]) && moved[i] == Table.Gone(balls[i], step) && Table.MovedBall(balls[i], moved[i]);
    }
  }

  lemma SameOnTable(before: Balls, after: Balls, ball: nat)
    requires ball <= Table.Count && forall i :: 0 <= i < Table.Count ==> after[i].Pocket == before[i].Pocket
    ensures OnTable(after, ball) == OnTable(before, ball)
    decreases Table.Count - ball
  { if ball < Table.Count { SameOnTable(before, after, ball + 1); } }

  // A contact changes no ball's place or pocket, and nothing at all of a ball in a pocket.
  lemma MeetMovesNone(balls: Balls, boost: Boost, contact: Contact, log: ContactLog, logged: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && contact.Kind != ContactKind.Pocket
    requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Table.Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    ensures var after := Table.Meet(balls, boost, contact, log, logged).0;
      forall i :: 0 <= i < Table.Count ==> after[i].Pocket == balls[i].Pocket && after[i].Place == balls[i].Place && (!Table.IsInPlay(balls[i]) ==> after[i] == balls[i])
  {
    if Table.Stands(balls, contact) {
      var after := Table.Resolve(balls, boost, contact).0;
      forall i | 0 <= i < Table.Count ensures after[i].Pocket == balls[i].Pocket && after[i].Place == balls[i].Place && (!Table.IsInPlay(balls[i]) ==> after[i] == balls[i]) {
        assert after[i] == balls[i].(Motion := after[i].Motion);
      }
    }
  }

  lemma Joined(a: seq<Contact>, b: seq<Contact>, c: seq<Contact>) ensures a + (b + c) == a + b + c {}

  // Everything the steps of a tick log, one after another.
  ghost function TickLog(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32): seq<Contact>
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    decreases Table.MostContacts - steps
  {
    hide Table.Step, StepLog;
    if steps < Table.MostContacts && left > 0 then
      var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
      StepLog(balls, left) + TickLog(after, next, blank, rest, steps + 1)
    else []
  }

  // The log plays no part in what a step does.
  lemma StepIgnoresLog(balls: Balls, boost: Boost, a: ContactLog, b: ContactLog, m: int32, n: int32, left: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && 0 <= m <= Table.LogSize && 0 <= n <= Table.LogSize
    ensures Table.Step(balls, boost, a, m, left).0 == Table.Step(balls, boost, b, n, left).0
    ensures Table.Step(balls, boost, a, m, left).1 == Table.Step(balls, boost, b, n, left).1
    ensures Table.Step(balls, boost, a, m, left).2 == Table.Step(balls, boost, b, n, left).2
  {
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    if !held {
      var (la, na) := Table.LogPotted(balls, after, a, m);
      var (lb, nb) := Table.LogPotted(balls, after, b, n);
      assert Table.Meet(after, boost, first.Contact, la, na).0 == Table.Meet(after, boost, first.Contact, lb, nb).0;
      assert Table.Meet(after, boost, first.Contact, la, na).1 == Table.Meet(after, boost, first.Contact, lb, nb).1;
    }
  }

  lemma {:isolate_assertions} TickLogs(balls: Balls, boost: Boost, blank: ContactLog, log: ContactLog, logged: int32, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts
    requires 0 <= logged && logged as int + OnTable(balls, 0) + (Table.MostContacts - steps) <= Table.LogSize
    ensures var (after, _, now, count) := Table.Tick_Loop1(balls, boost, log, logged, left, steps);
      now[..count] == log[..logged] + TickLog(balls, boost, blank, left, steps)
    decreases Table.MostContacts - steps
  {
    if steps < Table.MostContacts && left > 0 {
      var (rest, after, next, now, count) := Table.Step(balls, boost, log, logged, left);
      StepLogs(balls, boost, log, logged, left);
      StepIgnoresLog(balls, boost, log, blank, logged, 0, left);
      TickLogs(after, next, blank, now, count, rest, steps + 1);
      assert Table.Tick_Loop1(balls, boost, log, logged, left, steps) == Table.Tick_Loop1(after, next, now, count, rest, steps + 1);
      var tail := TickLog(after, next, blank, rest, steps + 1);
      assert TickLog(balls, boost, blank, left, steps) == StepLog(balls, left) + tail;
      Joined(log[..logged], StepLog(balls, left), tail);
    } else { assert log[..logged] + [] == log[..logged]; }
  }

  // THE THEOREM: a tick's log is all that its steps did, in order. It never runs out of room.
  lemma TheLogIsTrue(balls: Balls, boost: Boost, log: ContactLog)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit
    ensures var (after, _, now, count) := Table.Tick(balls, boost, log, 0);
      now[..count] == TickLog(balls, boost, log, Unit, 0)
  {
    TickLogs(balls, boost, log, log, 0, Unit, 0);
    assert log[..0] + TickLog(balls, boost, log, Unit, 0) == TickLog(balls, boost, log, Unit, 0);
  }

  // A ball that isn't on the table is as it was after a step, and after a tick.
  lemma OutStaysOut(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && 0 <= logged <= Table.LogSize
    ensures var after := Table.Step(balls, boost, log, logged, left).1; forall i :: 0 <= i < Table.Count && !Table.IsInPlay(balls[i]) ==> after[i] == balls[i]
  {
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    NoneComesBack(balls, first.Time, after);
    if !held { var (next, count) := Table.LogPotted(balls, after, log, logged); MeetMovesNone(after, boost, first.Contact, next, count); }
  }

  lemma {:isolate_assertions} OutLoop(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, steps: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= logged <= Table.LogSize && 0 <= steps <= Table.MostContacts
    ensures var after := Table.Tick_Loop1(balls, boost, log, logged, left, steps).0; forall i :: 0 <= i < Table.Count && !Table.IsInPlay(balls[i]) ==> after[i] == balls[i]
    decreases Table.MostContacts - steps
  {
    if steps < Table.MostContacts && left > 0 {
      var (rest, after, next, now, count) := Table.Step(balls, boost, log, logged, left);
      OutStaysOut(balls, boost, log, logged, left);
      OutLoop(after, next, now, count, rest, steps + 1);
      assert Table.Tick_Loop1(balls, boost, log, logged, left, steps) == Table.Tick_Loop1(after, next, now, count, rest, steps + 1);
    } else {
      var after := Table.Slow(balls);
      forall i | 0 <= i < Table.Count && !Table.IsInPlay(balls[i]) ensures after[i] == balls[i] { assert after[i] == Table.Slowed(balls[i]); }
    }
  }

  // THE THEOREM: nothing a tick does touches a ball that is in a pocket.
  lemma InAPocketForGood(balls: Balls, boost: Boost, log: ContactLog, logged: int32)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize
    ensures var after := Table.Tick(balls, boost, log, logged).0; forall i :: 0 <= i < Table.Count && !Table.IsInPlay(balls[i]) ==> after[i] == balls[i]
  { OutLoop(balls, boost, log, logged, Unit, 0); }
}

// What the judge is told (Reports): the first ball hit, whether a cushion was, and what dropped, all as logged.
module WhatIsReported {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import BallSet
  import BallSets
  import PoolRules
  import Reports
  import Table

  ghost predicate Real(seen: seq<Contact>) { forall i :: 0 <= i < |seen| ==> Table.IsReal(seen[i]) }

  // The report of a list of things that happened, one after another.
  function Told(report: Report, seen: seq<Contact>, struck: int32): Report requires Real(seen) && Reports.Sound(report) ensures Reports.Sound(Told(report, seen, struck)) decreases |seen|
  { if seen == [] then report else Told(Reports.WithOne(report, seen[0], struck), seen[1..], struck) }

  lemma WithIsTold(report: Report, log: ContactLog, logged: int32, struck: int32, entry: int32)
    requires Reports.Sound(report) && 0 <= entry <= logged <= Table.LogSize && (forall i :: 0 <= i < logged ==> Table.IsReal(log[i]))
    ensures Reports.With_Loop1(report, log, logged, struck, entry) == Told(report, log[entry..logged], struck)
    decreases logged - entry
  {
    if entry < logged {
      assert log[entry..logged][1..] == log[entry + 1..logged];
      WithIsTold(Reports.WithOne(report, log[entry], struck), log, logged, struck, entry + 1);
    }
  }

  // Tick by tick, or all at once: the same.
  lemma ToldInTurn(report: Report, first: seq<Contact>, second: seq<Contact>, struck: int32)
    requires Reports.Sound(report) && Real(first) && Real(second)
    ensures Real(first + second) && Told(report, first + second, struck) == Told(Told(report, first, struck), second, struck)
    decreases |first|
  {
    if first == [] { assert first + second == second; }
    else { assert (first + second)[1..] == first[1..] + second; ToldInTurn(Reports.WithOne(report, first[0], struck), first[1..], second, struck); }
  }

  ghost predicate CushionHit(seen: seq<Contact>) { exists i :: 0 <= i < |seen| && seen[i].Kind == ContactKind.Cushion }
  ghost predicate DroppedIn(seen: seq<Contact>, ball: int, pocket: int) { exists i :: 0 <= i < |seen| && seen[i].Kind == ContactKind.Pocket && seen[i].Ball == ball && seen[i].Other == pocket }
  ghost predicate HasDropped(seen: seq<Contact>, ball: int) { exists i :: 0 <= i < |seen| && seen[i].Kind == ContactKind.Pocket && seen[i].Ball == ball }

  // THE THEOREM: a cushion is reported if and only if one was hit.
  lemma CushionIsTrue(report: Report, seen: seq<Contact>, struck: int32)
    requires Reports.Sound(report) && Real(seen)
    ensures Told(report, seen, struck).Cushion <==> report.Cushion || CushionHit(seen)
    decreases |seen|
  {
    if seen != [] {
      CushionIsTrue(Reports.WithOne(report, seen[0], struck), seen[1..], struck);
      if CushionHit(seen) && seen[0].Kind != ContactKind.Cushion { var i :| 0 <= i < |seen| && seen[i].Kind == ContactKind.Cushion; assert seen[1..][i - 1] == seen[i]; }
      if CushionHit(seen[1..]) { var i :| 0 <= i < |seen[1..]| && seen[1..][i].Kind == ContactKind.Cushion; assert seen[i + 1] == seen[1..][i]; }
    }
  }

  // The first ball hit is the one the struck ball touched in the first contact of two balls, whatever comes after.
  function FirstContact(seen: seq<Contact>): (result: int) ensures -1 <= result < |seen| ensures result >= 0 ==> seen[result].Kind == ContactKind.Ball && forall i :: 0 <= i < result ==> seen[i].Kind != ContactKind.Ball ensures result < 0 ==> forall i :: 0 <= i < |seen| ==> seen[i].Kind != ContactKind.Ball
  {
    if seen == [] then -1 else if seen[0].Kind == ContactKind.Ball then 0 else
    var rest := FirstContact(seen[1..]);
    assert forall i :: 1 <= i < |seen| ==> seen[i] == seen[1..][i - 1];
    if rest < 0 then -1 else rest + 1
  }

  lemma FirstHitIsTrue(report: Report, seen: seq<Contact>, struck: int32)
    requires Reports.Sound(report) && Real(seen) && report.FirstHit == -1 && (forall i :: 0 <= i < |seen| && seen[i].Kind == ContactKind.Ball ==> seen[i].Other >= 0)
    ensures var first := FirstContact(seen); Told(report, seen, struck).FirstHit == if first < 0 then -1 else if seen[first].Ball == struck then seen[first].Other else seen[first].Ball
    decreases |seen|
  {
    if seen != [] {
      var next := Reports.WithOne(report, seen[0], struck);
      assert forall i :: 1 <= i < |seen| ==> seen[i] == seen[1..][i - 1];
      if seen[0].Kind == ContactKind.Ball { FirstHitStays(next, seen[1..], struck); } else { FirstHitIsTrue(next, seen[1..], struck); }
    }
  }

  lemma FirstHitStays(report: Report, seen: seq<Contact>, struck: int32)
    requires Reports.Sound(report) && Real(seen) && report.FirstHit >= 0
    ensures Told(report, seen, struck).FirstHit == report.FirstHit
    decreases |seen|
  { if seen != [] { FirstHitStays(Reports.WithOne(report, seen[0], struck), seen[1..], struck); } }

  // The pocketed balls are those that dropped.
  lemma {:isolate_assertions} PottedIsTrue(report: Report, seen: seq<Contact>, struck: int32, ball: int32)
    requires Reports.Sound(report) && Real(seen) && 0 <= ball < Table.Count
    ensures BallSet.Has(Told(report, seen, struck).Potted, ball) <==> BallSet.Has(report.Potted, ball) || HasDropped(seen, ball)
    decreases |seen|
  {
    if seen != [] {
      var one := seen[0];
      var next := Reports.WithOne(report, one, struck);
      PottedIsTrue(next, seen[1..], struck, ball);
      if one.Kind == ContactKind.Pocket { Added(report.Potted, one.Ball, ball); }
      if HasDropped(seen, ball) && !(one.Kind == ContactKind.Pocket && one.Ball == ball) { var i :| 0 <= i < |seen| && seen[i].Kind == ContactKind.Pocket && seen[i].Ball == ball; assert seen[1..][i - 1] == seen[i]; }
      if HasDropped(seen[1..], ball) { var i :| 0 <= i < |seen[1..]| && seen[1..][i].Kind == ContactKind.Pocket && seen[1..][i].Ball == ball; assert seen[i + 1] == seen[1..][i]; }
    }
  }
  lemma Added(balls: bv32, added: int32, ball: int32)
    requires 0 <= added < Table.Count && 0 <= ball < Table.Count
    ensures BallSet.Has(BallSet.Either(balls, BallSet.Only(added)), ball) <==> BallSet.Has(balls, ball) || ball == added
  { BallSets.HasEither(balls, BallSet.Only(added), ball); BallSets.SetOnly(added); BallSets.SetHas(BallSet.Only(added), ball); }
}

// The whole shot: its report is that of everything its ticks logged, from the first to the last.
module TheShotsReport {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened WhatHappened
  import opened WhatIsReported
  import Reports
  import Table
  import WholeShot

  ghost function ShotLog(balls: Balls, boost: Boost, log: ContactLog, tick: int32): seq<Contact>
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks
    decreases WholeShot.MostTicks - tick
  {
    var (goesOn, after, next, now, _) := WholeShot.Next(balls, boost, log, 0, tick);
    TickLog(balls, boost, log, Unit, 0) + if goesOn then ShotLog(after, next, now, tick + 1) else []
  }

  lemma NextIsATick(balls: Balls, boost: Boost, log: ContactLog, tick: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks
    ensures var next := WholeShot.Next(balls, boost, log, 0, tick); var now := Table.Tick(balls, boost, log, 0); next.3 == now.2 && next.4 == now.3
  {}

  // THE THEOREM.
  lemma {:isolate_assertions} TheReportIsTrue(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && Reports.Sound(report)
    ensures var seen := ShotLog(balls, boost, log, tick); Real(seen) && WholeShot.Play(balls, boost, report, log, struck, tick).2 == Told(report, seen, struck)
    decreases WholeShot.MostTicks - tick
  {
    var (goesOn, after, next, now, count) := WholeShot.Next(balls, boost, log, 0, tick);
    var here := TickLog(balls, boost, log, Unit, 0);
    NextIsATick(balls, boost, log, tick);
    TheLogIsTrue(balls, boost, log);
    assert Table.Real(log, 0) by { reveal Table.Real; }
    AllReal(now, count);
    assert now[..count] == here;
    WithIsTold(report, now, count, struck, 0);
    assert now[0..count] == now[..count];
    var told := Reports.With(report, now, count, struck);
    assert told == Told(report, here, struck);
    if goesOn {
      TheReportIsTrue(after, next, told, now, struck, tick + 1);
      ToldInTurn(report, here, ShotLog(after, next, now, tick + 1), struck);
    } else { assert here + [] == here; }
    PlayUnfolds(balls, boost, report, log, struck, tick);
  }

  lemma AllReal(log: ContactLog, count: int32) requires 0 <= count <= Table.LogSize && Table.Real(log, count) ensures Real(log[..count]) && forall i :: 0 <= i < count ==> Table.IsReal(log[i])
  { reveal Table.Real; }

  // The shot, one tick at a time.
  lemma PlayUnfolds(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && Reports.Sound(report) && Table.Real(log, 0)
    ensures var (goesOn, after, next, now, count) := WholeShot.Next(balls, boost, log, 0, tick); Table.Real(now, count)
    ensures var (goesOn, after, next, now, count) := WholeShot.Next(balls, boost, log, 0, tick); var told := Reports.With(report, now, count, struck);
      var all := WholeShot.Play(balls, boost, report, log, struck, tick);
      if goesOn then var rest := WholeShot.Play(after, next, told, now, struck, tick + 1); all.1 == rest.1 && all.2 == rest.2 else all.1 == after && all.2 == told
  {
    hide *; reveal WholeShot.Play, WholeShot.MostTicks, Table.LogSize, Unit;
    var (goesOn, after, next, now, count) := WholeShot.Next(balls, boost, log, 0, tick);
    var told := Reports.With(report, now, count, struck);
    LoopStep(balls, boost, report, log, struck, tick);
    if !goesOn { LoopEnds(after, next, told, now, struck, tick + 1); }
  }
  lemma LoopStep(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && Reports.Sound(report) && Table.Real(log, 0)
    ensures var (goesOn, after, next, now, count) := WholeShot.Next(balls, boost, log, 0, tick);
      WholeShot.Play_Loop1(balls, boost, report, log, struck, tick, true) == WholeShot.Play_Loop1(after, next, Reports.With(report, now, count, struck), now, struck, tick + 1, goesOn)
  { hide *; reveal WholeShot.Play_Loop1, WholeShot.MostTicks, Table.LogSize, Unit, CSharp.Add32; }
  lemma LoopEnds(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32)
    requires WholeShot.Legal(balls) && WholeShot.AllStill(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick <= WholeShot.MostTicks && Reports.Sound(report)
    ensures WholeShot.Play_Loop1(balls, boost, report, log, struck, tick, false) == (tick, balls, report)
  { hide *; reveal WholeShot.Play_Loop1, WholeShot.MostTicks, Unit; }
}
