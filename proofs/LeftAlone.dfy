include "Kernel.dfy"
include "Reports.dfy"
include "Movement.dfy"
include "TheShot.dfy"
// T13: "a ball at rest stays exactly where it is until something touches it", whatever the others are doing.
module LeftAlone {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened WhatHappened
  import opened OnlyTheStruck
  import AtRest
  import CushionTables
  import Friction
  import NoTeleports
  import Table
  import WholeShot

  // Some contact in the list is of that ball: it touched a cushion or a ball, or dropped.
  predicate Names(contact: Contact, i: int) { contact.Kind != ContactKind.None && (contact.Ball == i || (contact.Kind == ContactKind.Ball && contact.Other == i)) }
  ghost predicate Named(seen: seq<Contact>, i: int) { exists k :: 0 <= k < |seen| && Names(seen[k], i) }

  lemma OneStep(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, i: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit && 0 <= i < Table.Count
    requires WholeShot.Still(balls[i]) && !Named(StepLog(balls, left), i)
    ensures var after := Table.Step(balls, boost, log, logged, left).1; WholeShot.Still(after[i]) && AtRest.Same(balls[i], after[i])
  {
    var first, moved, held, checked, noted, count := NoTeleports.InParts(balls, boost, log, logged, left);
    StepLogUnfolds(balls, left);
    OnTheWay(balls, first.Time, i);
    StaysThere(balls, first.Time, i);
    hide Table.Step, Table.First, Table.Move, Table.Guard, Table.LogPotted, StepLog, Dropped, Table.Resolve;
    if !held && Table.Stands(checked, first.Contact) {
      var seen := StepLog(balls, left);
      assert seen == Dropped(balls, checked, 0) + [first.Contact];
      assert seen[|seen| - 1] == first.Contact;
      assert !Names(first.Contact, i);
      OnlyThose(checked, boost, first.Contact, i);
    }
  }
  lemma StaysThere(balls: Balls, step: int32, i: int)
    requires WholeShot.Legal(balls) && 0 <= step <= Unit && 0 <= i < Table.Count && WholeShot.Still(balls[i])
    ensures var after := Table.Guard(balls, Table.Move(balls, step)).1; AtRest.Same(balls[i], after[i])
  {
    var moved := Table.Move(balls, step);
    GuardOnlyHolds(balls, moved);
    reveal AllKeptOrHeld;
    var after := Table.Guard(balls, moved).1;
    assert KeptOrHeld(balls[i], moved[i], after[i]) && moved[i] == Table.Gone(balls[i], step) by { hide Table.Guard, Table.Move; }
    NoTeleports.GoneIsShort(balls[i], step);
  }
  lemma OnlyThose(balls: Balls, boost: Boost, contact: Contact, i: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= i < Table.Count && !Names(contact, i) && contact.Kind != ContactKind.Pocket
    requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Table.Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    requires Table.Stands(balls, contact)
    ensures Table.Resolve(balls, boost, contact).0[i] == balls[i]
  {}

  lemma Rest(balls: Balls, boost: Boost, blank: ContactLog, log: ContactLog, logged: int32, left: int32, steps: int32, i: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= i < Table.Count
    requires WholeShot.Still(balls[i]) && !Named(TickLog(balls, boost, blank, left, steps), i)
    ensures var after := Table.Tick_Loop1(balls, boost, log, logged, left, steps).0; WholeShot.Still(after[i]) && AtRest.Same(balls[i], after[i])
    decreases Table.MostContacts - steps
  {
    hide Table.Step, StepLog, Table.Slow;
    if steps < Table.MostContacts && left > 0 {
      var (rest, after, next, now, count) := Table.Step(balls, boost, log, logged, left);
      StepIgnoresLog(balls, boost, log, blank, logged, 0, left);
      var here, later := StepLog(balls, left), TickLog(after, next, blank, rest, steps + 1);
      assert TickLog(balls, boost, blank, left, steps) == here + later;
      NotInEither(here, later, i);
      OneStep(balls, boost, log, logged, left, i);
      Rest(after, next, blank, now, count, rest, steps + 1, i);
    } else { SlowStays(balls, i); }
  }
  lemma NotInEither(a: seq<Contact>, b: seq<Contact>, i: int) requires !Named(a + b, i) ensures !Named(a, i) && !Named(b, i)
  {
    if Named(a, i) { var k :| 0 <= k < |a| && Names(a[k], i); assert (a + b)[k] == a[k]; }
    if Named(b, i) { var k :| 0 <= k < |b| && Names(b[k], i); assert (a + b)[|a| + k] == b[k]; }
  }
  lemma SlowStays(balls: Balls, i: int) requires WholeShot.Legal(balls) && 0 <= i < Table.Count && WholeShot.Still(balls[i])
    ensures var after := Table.Slow(balls); WholeShot.Still(after[i]) && AtRest.Same(balls[i], after[i])
  { assert Table.SaneBall(balls[i]); assert Table.Slow(balls)[i] == Table.Slowed(balls[i]); }

  // THE THEOREM: a ball at rest is as it was after a tick, unless the tick's log says that something touched it.
  lemma T13_LeftAlone(balls: Balls, boost: Boost, log: ContactLog, i: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= i < Table.Count && WholeShot.Still(balls[i])
    ensures var (after, _, now, count) := Table.Tick(balls, boost, log, 0); Named(now[..count], i) || (WholeShot.Still(after[i]) && AtRest.Same(balls[i], after[i]))
  {
    TheLogIsTrue(balls, boost, log);
    if !Named(TickLog(balls, boost, log, Unit, 0), i) { hide Table.Tick_Loop1; Rest(balls, boost, log, log, 0, Unit, 0, i); }
  }
}
