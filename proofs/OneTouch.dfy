include "Kernel.dfy"
include "Reports.dfy"
include "Movement.dfy"
include "TheShot.dfy"
include "LeftAlone.dfy"
// T41: "one touch is one collision: the same two don't collide again until they part or something pushes them together".
// Two balls that have collided go apart, or side by side, to the last bit; and as long as nothing else touches either, that is so
// after every step of the tick, rounding and all. What is left to push them together is what the rule names: another contact, the
// break's boost, or their own spin, roll or friction, which act between ticks.
module OneTouch {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened WhatHappened
  import opened LeftAlone
  import Bounces
  import Contacts
  import Cushions
  import CushionTables
  import Fix
  import Friction
  import NoTeleports
  import Table
  import Vectors
  import WholeShot

  // How fast one side of the distance between two balls grows.
  function Grows(p: int, q: int, v: int, w: int): int { (p - q) * (v - w) }
  // Not getting closer.
  predicate Parting(a: Ball, b: Ball) { Table.IsInPlay(a) && Table.IsInPlay(b) ==> Grows(a.Place.X, b.Place.X, a.Motion.Velocity.X, b.Motion.Velocity.X) + Grows(a.Place.Y, b.Place.Y, a.Motion.Velocity.Y, b.Motion.Velocity.Y) >= 0 }

  lemma EitherWay(a: Ball, b: Ball) requires Parting(a, b) ensures Parting(b, a)
  { Turned(a.Place.X, b.Place.X, a.Motion.Velocity.X, b.Motion.Velocity.X); Turned(a.Place.Y, b.Place.Y, a.Motion.Velocity.Y, b.Motion.Velocity.Y); }
  lemma Turned(p: int, q: int, v: int, w: int) ensures Grows(p, q, v, w) == Grows(q, p, w, v) { assert (p - q) * (v - w) == (-(q - p)) * (-(w - v)); }

  // They don't meet.
  lemma NoMeeting(a: Ball, b: Ball)
    requires Table.SaneBall(a) && Table.SaneBall(b) && Table.IsInPlay(a) && Table.IsInPlay(b) && Parting(a, b)
    ensures Table.TimeBetween(a, b) == Contacts.Never
  {
    var apart, closing := Vectors.Less(a.Place, b.Place), Vectors.Less(a.Motion.Velocity, b.Motion.Velocity);
    assert apart.X * closing.X == Grows(a.Place.X, b.Place.X, a.Motion.Velocity.X, b.Motion.Velocity.X);
    assert apart.Y * closing.Y == Grows(a.Place.Y, b.Place.Y, a.Motion.Velocity.Y, b.Motion.Velocity.Y);
    NotClosing(apart, closing);
    hide Contacts.TimeToBall, Grows;
  }
  lemma NotClosing(apart: Vec, closing: Vec)
    requires Vectors.Bounded(apart) && Within(closing.X, Contacts.FastestClosing) && Within(closing.Y, Contacts.FastestClosing) && Vectors.Bounded(closing) && apart.X * closing.X + apart.Y * closing.Y >= 0
    ensures Contacts.TimeToBall(apart, closing) == Contacts.Never
  { hide Contacts.AreClosing, Contacts.TimeToTouch, Contacts.Constant, Vectors.Bounded; }

  // A part of a tick on: each side has only grown the way it was growing.
  lemma OneSide(p: int, q: int, v: int, w: int, t: int, p': int, q': int)
    requires 0 <= t && p' == p + v * t / Unit && q' == q + w * t / Unit
    ensures Grows(p', q', v, w) >= Grows(p, q, v, w)
  {
    var more := v * t / Unit - w * t / Unit;
    if v >= w { MulMono(w, v, t); DivMono(w * t, v * t); ProductPositive(more, v - w); } else { MulMono(v, w, t); DivMono(v * t, w * t); ProductPositive(-more, w - v); assert more * (v - w) == (-more) * (w - v); }
    assert (p - q + more) * (v - w) == (p - q) * (v - w) + more * (v - w);
  }
  lemma MulMono(a: int, b: int, t: int) requires a <= b && 0 <= t ensures a * t <= b * t {}
  lemma DivMono(a: int, b: int) requires a <= b ensures a / Unit <= b / Unit {}
  lemma ProductPositive(a: int, b: int) requires a >= 0 && b >= 0 ensures a * b >= 0 {}

  lemma GoesTo(ball: Ball, t: int32) requires Table.SaneBall(ball) && 0 <= t <= Unit && Table.IsInPlay(Table.Gone(ball, t))
    ensures var after := Table.Gone(ball, t); Table.IsInPlay(ball) && after.Motion.Velocity == ball.Motion.Velocity && after.Place.X == ball.Place.X + ball.Motion.Velocity.X * t / Unit && after.Place.Y == ball.Place.Y + ball.Motion.Velocity.Y * t / Unit
  { reveal Fix.Times(); }
  lemma GoOn(a: Ball, b: Ball, t: int32)
    requires Table.SaneBall(a) && Table.SaneBall(b) && 0 <= t <= Unit && Parting(a, b)
    ensures Parting(Table.Gone(a, t), Table.Gone(b, t))
  {
    var x, y := Table.Gone(a, t), Table.Gone(b, t);
    if Table.IsInPlay(x) && Table.IsInPlay(y) {
      GoesTo(a, t); GoesTo(b, t);
      hide Table.Gone;
      OneSide(a.Place.X, b.Place.X, a.Motion.Velocity.X, b.Motion.Velocity.X, t, x.Place.X, y.Place.X);
      OneSide(a.Place.Y, b.Place.Y, a.Motion.Velocity.Y, b.Motion.Velocity.Y, t, x.Place.Y, y.Place.Y);
    }
  }

  // Something else touches ball i in this step: the contact it ends with is of it, or the guard holds it.
  ghost predicate Disturbed(balls: Balls, left: int32, i: int) requires WholeShot.Legal(balls) && 0 < left <= Unit && 0 <= i < Table.Count
  {
    var first := Table.First(balls, left);
    var moved := Table.Move(balls, first.Time);
    var after := Table.Guard(balls, moved).1;
    after[i] != moved[i] || (Table.Stands(after, first.Contact) && Names(first.Contact, i))
  }
  lemma GoneIs(balls: Balls, time: int32, i: int) requires Table.AllSane(balls) && 0 <= time <= Unit && 0 <= i < Table.Count ensures Table.Move(balls, time)[i] == Table.Gone(balls[i], time) {}

  lemma StillParting(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, i: int, j: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit && 0 <= i < Table.Count && 0 <= j < Table.Count
    requires Parting(balls[i], balls[j]) && !Disturbed(balls, left, i) && !Disturbed(balls, left, j)
    ensures var after := Table.Step(balls, boost, log, logged, left).1; Parting(after[i], after[j])
  {
    var first, moved, held, checked, noted, count := NoTeleports.InParts(balls, boost, log, logged, left);
    GoneIs(balls, first.Time, i); GoneIs(balls, first.Time, j);
    assert Table.SaneBall(balls[i]) && Table.SaneBall(balls[j]);
    GoOn(balls[i], balls[j], first.Time);
    assert checked[i] == moved[i] && checked[j] == moved[j];
    hide Table.Step, Table.First, Table.Move, Table.Guard, Table.LogPotted, Table.Resolve, Table.Gone, Parting;
    if !held && Table.Stands(checked, first.Contact) { OnlyThose(checked, boost, first.Contact, i); OnlyThose(checked, boost, first.Contact, j); }
  }

  // ---- the first contact of a step isn't theirs ----

  predicate IsOf(contact: Contact, i: int, j: int) { contact.Kind == ContactKind.Ball && ((contact.Ball == i && contact.Other == j) || (contact.Ball == j && contact.Other == i)) }
  lemma PairLoop(balls: Balls, number: int32, first: Meeting, best: Meeting, other: int32, i: int, j: int)
    requires Table.AllSane(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= other <= number && 0 <= best.Time <= first.Time <= Unit && 0 <= i < Table.Count && 0 <= j < Table.Count && Parting(balls[i], balls[j]) && !IsOf(best.Contact, i, j)
    requires best == first || (1 <= best.Time <= first.Time && best.Contact.Kind == ContactKind.Ball && best.Contact.Ball == number && 0 <= best.Contact.Other < number && Table.IsInPlay(balls[best.Contact.Other]))
    ensures !IsOf(Table.FirstPair_Loop1(balls, number, first, best, other).Contact, i, j)
    decreases number - other
  {
    if other < number {
      if Table.IsInPlay(balls[other]) {
        var time := Table.TimeBetween(balls[number], balls[other]);
        if (number as int, other as int) == (i, j) { NoMeeting(balls[i], balls[j]); } else if (number as int, other as int) == (j, i) { EitherWay(balls[i], balls[j]); NoMeeting(balls[j], balls[i]); }
        hide Parting, Table.TimeBetween;
        PairLoop(balls, number, first, if time <= best.Time then Meeting(time, Contact(ContactKind.Ball, number, other)) else best, other + 1, i, j);
      } else { hide Parting; PairLoop(balls, number, first, best, other + 1, i, j); }
    }
  }
  lemma CushionIsNot(ball: Ball, number: int32, first: Meeting, i: int, j: int)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= number < Table.Count && 0 <= first.Time <= Unit && !IsOf(first.Contact, i, j)
    ensures !IsOf(Table.FirstCushion(ball, number, first).Contact, i, j)
  { hide Table.FirstCushion; }
  lemma FirstLoop(balls: Balls, left: int32, cushion: Meeting, pair: Meeting, ball: int32, i: int, j: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= ball <= Table.Count && 0 <= i < Table.Count && 0 <= j < Table.Count && Parting(balls[i], balls[j]) && !IsOf(cushion.Contact, i, j) && !IsOf(pair.Contact, i, j)
    requires 0 <= cushion.Time <= left && Table.SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= left && Table.SaneContact(balls, pair.Contact)
    ensures !IsOf(Table.First_Loop1(balls, left, cushion, pair, ball).Contact, i, j)
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      if Table.IsInPlay(balls[ball]) {
        CushionIsNot(balls[ball], ball, cushion, i, j);
        PairLoop(balls, ball, pair, pair, 0, i, j);
        hide Table.FirstCushion, Parting;
        assert Table.FirstPair(balls, ball, pair) == Table.FirstPair_Loop1(balls, ball, pair, pair, 0);
        FirstLoop(balls, left, Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair), ball + 1, i, j);
      } else { hide Parting; FirstLoop(balls, left, cushion, pair, ball + 1, i, j); }
    }
  }
  lemma NotTheirs(balls: Balls, left: int32, i: int, j: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= i < Table.Count && 0 <= j < Table.Count && Parting(balls[i], balls[j])
    ensures !IsOf(Table.First(balls, left).Contact, i, j)
  { FirstLoop(balls, left, Meeting(left, Contact(ContactKind.None, 0, 0)), Meeting(left, Contact(ContactKind.None, 0, 0)), 0, i, j); }

  // ---- they part when they have collided ----

  // The balls when the step's contact comes, and that it is one that the balls take: no guard stood in for it.
  ghost function There(balls: Balls, left: int32): (there: Balls) requires WholeShot.Legal(balls) && 0 < left <= Unit ensures WholeShot.Legal(there)
  { var first := Table.First(balls, left); Table.Guard(balls, Table.Move(balls, first.Time)).1 }
  ghost predicate CollidesAt(balls: Balls, left: int32) requires WholeShot.Legal(balls) && 0 < left <= Unit
  { var first := Table.First(balls, left); !Table.Guard(balls, Table.Move(balls, first.Time)).0 && Table.Stands(There(balls, left), first.Contact) }
  lemma {:isolate_assertions} EndsWithIt(balls: Balls, boost: Boost, blank: ContactLog, left: int32) returns (there: Balls)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && CollidesAt(balls, left)
    ensures there == There(balls, left)
    ensures var contact := Table.First(balls, left).Contact; Table.Stands(there, contact) && contact.Kind != ContactKind.Pocket && contact.Kind != ContactKind.None && 0 <= contact.Ball < Table.Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> 0 <= contact.Other < contact.Ball && Table.IsInPlay(there[contact.Ball]) && Table.IsInPlay(there[contact.Other]) && Table.Apart(there[contact.Other].Place, there[contact.Ball].Place))
    ensures Table.Step(balls, boost, blank, 0, left).1 == Table.Resolve(there, boost, Table.First(balls, left).Contact).0
  {
    var first, moved, held, checked, noted, count := NoTeleports.InParts(balls, boost, blank, 0, left);
    there := checked;
    hide Table.Step, Table.First, Table.Move, Table.Guard, Table.LogPotted, Table.Resolve;
    if first.Contact.Kind == ContactKind.Ball { assert Table.PairApart(checked[first.Contact.Other], checked[first.Contact.Ball]); }
  }

  // The break's extra power acts on neither.
  predicate NoBoost(boost: Boost, balls: Balls, contact: Contact) requires 0 <= contact.Ball < Table.Count && 0 <= contact.Other < Table.Count && Table.AllSane(balls) { !boost.On || (!Bounces.InBoost(contact.Other, balls[contact.Other].Place) && !Bounces.InBoost(contact.Ball, balls[contact.Ball].Place)) }

  lemma {:isolate_assertions} TheyPart(balls: Balls, boost: Boost, contact: Contact)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && contact.Kind == ContactKind.Ball && 0 <= contact.Other < contact.Ball < Table.Count && Table.Stands(balls, contact) && NoBoost(boost, balls, contact)
    ensures var after := Table.Resolve(balls, boost, contact).0; Parting(after[contact.Other], after[contact.Ball])
  {
    var other, ball := balls[contact.Other], balls[contact.Ball];
    assert Table.SaneBall(other) && Table.SaneBall(ball) && Table.PairApart(other, ball);
    var apart := Vectors.Less(ball.Place, other.Place);
    var after, now := Table.Resolve(balls, boost, contact).0, Table.Resolve(balls, boost, contact).1;
    var (a, b) := Bounces.Pair(other.Motion, ball.Motion, apart, false, false, now.Factor);
    hide Bounces.Pair, Bounces.BoostFor, Bounces.InBoost;
    assert after[contact.Other] == other.(Motion := a) && after[contact.Ball] == ball.(Motion := b);
    Facing(other.Place, ball.Place, a.Velocity, b.Velocity, apart);
  }
  lemma Facing(p: Vec, q: Vec, v: Vec, w: Vec, apart: Vec)
    requires Within(v.X - w.X, 0x80_0000) && Within(v.Y - w.Y, 0x80_0000) && Within(v.X, 0x40_0000) && Within(v.Y, 0x40_0000) && Within(w.X, 0x40_0000) && Within(w.Y, 0x40_0000) && apart.X as int == q.X as int - p.X as int && apart.Y as int == q.Y as int - p.Y as int && Within(apart.X, 0x200_0000) && Within(apart.Y, 0x200_0000)
    requires Bounces.Going(Vectors.Less(v, w), apart) <= 0
    ensures Grows(p.X, q.X, v.X, w.X) + Grows(p.Y, q.Y, v.Y, w.Y) >= 0
  {
    var d := Vectors.Less(v, w);
    assert d.X as int == v.X as int - w.X as int && d.Y as int == v.Y as int - w.Y as int;
    assert Grows(p.X, q.X, v.X, w.X) == -(d.X as int * apart.X as int); assert Grows(p.Y, q.Y, v.Y, w.Y) == -(d.Y as int * apart.Y as int);
  }

  // ---- for the rest of the tick ----

  // They collide once more in this tick, before anything else has touched either.
  ghost predicate Again(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, i: int, j: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= i < Table.Count && 0 <= j < Table.Count
    decreases Table.MostContacts - steps
  {
    hide Table.Step, Table.First;
    steps < Table.MostContacts && left > 0 && (IsOf(Table.First(balls, left).Contact, i, j)
      || (!Disturbed(balls, left, i) && !Disturbed(balls, left, j) && (var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left); Again(after, next, blank, rest, steps + 1, i, j))))
  }
  lemma NeverAgain(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, i: int, j: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= i < Table.Count && 0 <= j < Table.Count && Parting(balls[i], balls[j])
    ensures !Again(balls, boost, blank, left, steps, i, j)
    decreases Table.MostContacts - steps
  {
    hide Table.Step, Table.First, Parting, Disturbed;
    if steps < Table.MostContacts && left > 0 {
      NotTheirs(balls, left, i, j);
      if !Disturbed(balls, left, i) && !Disturbed(balls, left, j) {
        StillParting(balls, boost, blank, 0, left, i, j);
        var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
        NeverAgain(after, next, blank, rest, steps + 1, i, j);
      }
    }
  }
  // THE THEOREM: two balls that have collided don't collide again in that tick, unless something else touches one of them first (or
  // the break's extra power acts on one).
  lemma {:isolate_assertions} T41_OneTouchIsOneCollision(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && 0 <= steps < Table.MostContacts
    requires CollidesAt(balls, left) && Table.First(balls, left).Contact.Kind == ContactKind.Ball && NoBoost(boost, There(balls, left), Table.First(balls, left).Contact)
    ensures var contact := Table.First(balls, left).Contact; var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left); !Again(after, next, blank, rest, steps + 1, contact.Other, contact.Ball)
  {
    hide *; reveal WholeShot.Legal, CollidesAt;
    var checked := EndsWithIt(balls, boost, blank, left);
    var first := Table.First(balls, left);
    var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
    TheyPart(checked, boost, first.Contact);
    NeverAgain(after, next, blank, rest, steps + 1, first.Contact.Other, first.Contact.Ball);
  }

  // ---- and off a cushion ----

  predicate Leaves(ball: Ball, c: int) requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count { Table.IsInPlay(ball) ==> Cushions.Closing(ball.Motion.Velocity, c) <= 0 }
  predicate IsOff(contact: Contact, i: int, c: int) { contact.Kind == ContactKind.Cushion && contact.Ball == i && contact.Other == c }

  lemma CushionLoop(ball: Ball, number: int32, first: Meeting, best: Meeting, cushion: int32, i: int, c: int)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= number < Table.Count && 0 <= cushion <= CushionTables.Count && 0 <= best.Time <= first.Time <= Unit && 0 <= c < CushionTables.Count && (number as int == i ==> Leaves(ball, c)) && !IsOff(best.Contact, i, c)
    requires best == first || (0 <= best.Time < first.Time && best.Contact.Kind == ContactKind.Cushion && best.Contact.Ball == number && 0 <= best.Contact.Other < CushionTables.Count)
    ensures !IsOff(Table.FirstCushion_Loop1(ball, number, first, best, cushion).Contact, i, c)
    decreases CushionTables.Count - cushion
  {
    if cushion < CushionTables.Count {
      var time := Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, cushion);
      if number as int == i && cushion as int == c { assert time == Contacts.Never; }
      hide Cushions.TimeToCushion, Leaves;
      CushionLoop(ball, number, first, if time < best.Time then Meeting(time, Contact(ContactKind.Cushion, number, cushion)) else best, cushion + 1, i, c);
    }
  }
  lemma NotFromIt(ball: Ball, number: int32, first: Meeting, i: int, c: int)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= number < Table.Count && 0 <= first.Time <= Unit && 0 <= c < CushionTables.Count && (number as int == i ==> Leaves(ball, c)) && !IsOff(first.Contact, i, c)
    ensures !IsOff(Table.FirstCushion(ball, number, first).Contact, i, c)
  { CushionLoop(ball, number, first, first, 0, i, c); hide Table.FirstCushion_Loop1; }
  lemma NoneOff(balls: Balls, left: int32, cushion: Meeting, pair: Meeting, ball: int32, i: int, c: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= ball <= Table.Count && 0 <= i < Table.Count && 0 <= c < CushionTables.Count && Leaves(balls[i], c) && !IsOff(cushion.Contact, i, c) && !IsOff(pair.Contact, i, c)
    requires 0 <= cushion.Time <= left && Table.SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= left && Table.SaneContact(balls, pair.Contact)
    ensures !IsOff(Table.First_Loop1(balls, left, cushion, pair, ball).Contact, i, c)
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      if Table.IsInPlay(balls[ball]) {
        NotFromIt(balls[ball], ball, cushion, i, c);
        assert !IsOff(Table.FirstPair(balls, ball, pair).Contact, i, c) by { hide Table.FirstPair; }
        hide Table.FirstCushion, Table.FirstPair, Leaves, IsOff;
        NoneOff(balls, left, Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair), ball + 1, i, c);
      } else { hide Leaves; NoneOff(balls, left, cushion, pair, ball + 1, i, c); }
    }
  }
  lemma NotOffIt(balls: Balls, left: int32, i: int, c: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= i < Table.Count && 0 <= c < CushionTables.Count && Leaves(balls[i], c)
    ensures !IsOff(Table.First(balls, left).Contact, i, c)
  { hide Leaves; NoneOff(balls, left, Meeting(left, Contact(ContactKind.None, 0, 0)), Meeting(left, Contact(ContactKind.None, 0, 0)), 0, i, c); }

  lemma StillLeaves(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, i: int, c: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit && 0 <= i < Table.Count && 0 <= c < CushionTables.Count
    requires Leaves(balls[i], c) && !Disturbed(balls, left, i)
    ensures Leaves(Table.Step(balls, boost, log, logged, left).1[i], c)
  {
    var first, moved, held, checked, noted, count := NoTeleports.InParts(balls, boost, log, logged, left);
    GoneIs(balls, first.Time, i);
    assert Table.SaneBall(balls[i]);
    if Table.IsInPlay(moved[i]) { GoesTo(balls[i], first.Time); }
    assert checked[i] == moved[i] && Leaves(checked[i], c);
    hide Table.Step, Table.First, Table.Move, Table.Guard, Table.LogPotted, Table.Resolve, Table.Gone, Leaves;
    if !held && Table.Stands(checked, first.Contact) { OnlyThose(checked, boost, first.Contact, i); }
  }

  ghost predicate AgainOff(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, i: int, c: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= i < Table.Count
    decreases Table.MostContacts - steps
  {
    hide Table.Step, Table.First;
    steps < Table.MostContacts && left > 0 && (IsOff(Table.First(balls, left).Contact, i, c) || (!Disturbed(balls, left, i) && (var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left); AgainOff(after, next, blank, rest, steps + 1, i, c))))
  }
  lemma NeverOffAgain(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32, i: int, c: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= i < Table.Count && 0 <= c < CushionTables.Count && Leaves(balls[i], c)
    ensures !AgainOff(balls, boost, blank, left, steps, i, c)
    decreases Table.MostContacts - steps
  {
    hide Table.Step, Table.First, Leaves, Disturbed;
    if steps < Table.MostContacts && left > 0 {
      NotOffIt(balls, left, i, c);
      if !Disturbed(balls, left, i) {
        StillLeaves(balls, boost, blank, 0, left, i, c);
        var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
        NeverOffAgain(after, next, blank, rest, steps + 1, i, c);
      }
    }
  }
  lemma ItLeaves(balls: Balls, boost: Boost, contact: Contact)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && contact.Kind == ContactKind.Cushion && 0 <= contact.Ball < Table.Count && 0 <= contact.Other < CushionTables.Count && Table.Stands(balls, contact)
    ensures Leaves(Table.Resolve(balls, boost, contact).0[contact.Ball], contact.Other)
  {
    var ball, normal, facing := balls[contact.Ball], Cushions.Normal(contact.Other), Cushions.Facing(contact.Other);
    assert Table.SaneBall(ball);
    assert Table.Resolve(balls, boost, contact).0[contact.Ball] == ball.(Motion := Bounces.OffCushion(ball.Motion, normal, facing));
    assert Bounces.Going(Bounces.OffCushion(ball.Motion, normal, facing).Velocity, facing) >= 0;
    hide Bounces.OffCushion, Cushions.Normal;
  }
  // THE THEOREM: a ball that has bounced off a cushion doesn't bounce off the same one again in that tick, unless something else touches
  // it first.
  lemma {:isolate_assertions} T41_OneBounce(balls: Balls, boost: Boost, blank: ContactLog, left: int32, steps: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 < left <= Unit && 0 <= steps < Table.MostContacts
    requires CollidesAt(balls, left) && Table.First(balls, left).Contact.Kind == ContactKind.Cushion
    ensures var contact := Table.First(balls, left).Contact; var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left); !AgainOff(after, next, blank, rest, steps + 1, contact.Ball, contact.Other)
  {
    hide *; reveal WholeShot.Legal, CollidesAt;
    var checked := EndsWithIt(balls, boost, blank, left);
    var first := Table.First(balls, left);
    var (rest, after, next, _, _) := Table.Step(balls, boost, blank, 0, left);
    ItLeaves(checked, boost, first.Contact);
    NeverOffAgain(after, next, blank, rest, steps + 1, first.Contact.Ball, first.Contact.Other);
  }
}
