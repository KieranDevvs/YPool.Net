include "Kernel.dfy"
// What the kernel's tick promises, whatever the table and however the balls move. T3 (on the table), T4 (not in one another),
// T1 (it ends) and T2 (no overflow) are in the contracts of Table.Tick itself: AllSane and AllApart, before and after.

// The first contact is the first: nothing meets sooner than the time a step takes.
module TheFirst {
  import opened Arithmetic
  import opened KernelTypes
  import Contacts
  import CushionTables
  import Cushions
  import Table
  import TableArea
  import Vectors

  // The ball's way through a whole tick stays inside the long cushions, where no cushion lies.
  predicate Inside(ball: Ball) requires Table.SaneBall(ball) && Table.IsInPlay(ball)
  {
    TableArea.Inside(ball.Place, 0) && TableArea.Inside(Vectors.Add(ball.Place, ball.Motion.Velocity), 0)
  }

  // No cushion before `time`.
  ghost predicate NoCushionBefore(ball: Ball, time: int) requires Table.SaneBall(ball) && Table.IsInPlay(ball)
  {
    Inside(ball) || forall c :: 0 <= c < CushionTables.Count ==> time <= Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c)
  }

  ghost predicate NoBallBefore(balls: Balls, number: int, time: int) requires Table.AllSane(balls) && 0 <= number < Table.Count
  {
    Table.IsInPlay(balls[number]) ==> forall other :: 0 <= other < number && Table.IsInPlay(balls[other]) ==> time <= Table.TimeBetween(balls[number], balls[other])
  }

  lemma CushionLoop(ball: Ball, number: int, first: Meeting, best: Meeting, cushion: int)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= number < Table.Count && 0 <= cushion <= CushionTables.Count && 0 <= best.Time <= first.Time <= Unit
    requires best == first || (0 <= best.Time < first.Time && best.Contact.Kind == ContactKind.Cushion && best.Contact.Ball == number && 0 <= best.Contact.Other < CushionTables.Count)
    ensures Table.FirstCushion_Loop1(ball, number, first, best, cushion).Time <= best.Time
    ensures forall c :: cushion <= c < CushionTables.Count ==> Table.FirstCushion_Loop1(ball, number, first, best, cushion).Time <= Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c)
    decreases CushionTables.Count - cushion
  {
    if cushion < CushionTables.Count {
      var time := Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, cushion);
      var next := if time < best.Time then Meeting(time, Contact(ContactKind.Cushion, number, cushion)) else best;
      CushionLoop(ball, number, first, next, cushion + 1);
    }
  }

  lemma FirstCushionIsFirst(ball: Ball, number: int, first: Meeting)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && 0 <= number < Table.Count && 0 <= first.Time <= Unit
    ensures Table.FirstCushion(ball, number, first).Time <= first.Time
    ensures NoCushionBefore(ball, Table.FirstCushion(ball, number, first).Time)
  {
    if !Inside(ball) { CushionLoop(ball, number, first, first, 0); }
  }

  lemma PairLoop(balls: Balls, number: int, first: Meeting, best: Meeting, other: int)
    requires Table.AllSane(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= other <= number && 0 <= best.Time <= first.Time <= Unit
    requires best == first || (1 <= best.Time <= first.Time && best.Contact.Kind == ContactKind.Ball && best.Contact.Ball == number && 0 <= best.Contact.Other < number && Table.IsInPlay(balls[best.Contact.Other]))
    ensures Table.FirstPair_Loop1(balls, number, first, best, other).Time <= best.Time
    ensures forall o :: other <= o < number && Table.IsInPlay(balls[o]) ==> Table.FirstPair_Loop1(balls, number, first, best, other).Time <= Table.TimeBetween(balls[number], balls[o])
    decreases number - other
  {
    if other < number {
      if !Table.IsInPlay(balls[other]) { PairLoop(balls, number, first, best, other + 1); }
      else {
        var time := Table.TimeBetween(balls[number], balls[other]);
        var next := if time <= best.Time then Meeting(time, Contact(ContactKind.Ball, number, other)) else best;
        PairLoop(balls, number, first, next, other + 1);
      }
    }
  }

  lemma BallsLoop(balls: Balls, left: int, cushion: Meeting, pair: Meeting, ball: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= ball <= Table.Count
    requires 0 <= cushion.Time <= left && Table.SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= left && Table.SaneContact(balls, pair.Contact)
    requires cushion.Contact.Kind == ContactKind.None ==> cushion.Time == left
    ensures var time := Table.First_Loop1(balls, left, cushion, pair, ball).Time;
      time <= cushion.Time && time <= pair.Time && (forall i :: ball <= i < Table.Count && Table.IsInPlay(balls[i]) ==> NoCushionBefore(balls[i], time)) && (forall i :: ball <= i < Table.Count ==> NoBallBefore(balls, i, time))
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      if Table.IsInPlay(balls[ball]) {
        var nextCushion, nextPair := Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair);
        FirstCushionIsFirst(balls[ball], ball, cushion);
        PairLoop(balls, ball, pair, pair, 0);
        BallsLoop(balls, left, nextCushion, nextPair, ball + 1);
      } else { BallsLoop(balls, left, cushion, pair, ball + 1); }
    }
  }

  lemma FirstIsFirst(balls: Balls, left: int)
    requires Table.AllSane(balls) && 0 < left <= Unit
    ensures var time := Table.First(balls, left).Time;
      (forall i :: 0 <= i < Table.Count && Table.IsInPlay(balls[i]) ==> NoCushionBefore(balls[i], time)) && (forall i :: 0 <= i < Table.Count ==> NoBallBefore(balls, i, time))
  {
    var none := Meeting(left, Contact(ContactKind.None, 0, 0));
    assert Table.First(balls, left) == Table.First_Loop1(balls, left, none, none, 0) && 0 <= none.Time <= left && Table.SaneContact(balls, none.Contact) && 0 <= 0 <= Table.Count;
    hide *;
    BallsLoop(balls, left, none, none, 0);
  }
}

// T13: ticking a table at rest changes nothing on it.
module AtRest {
  import opened Arithmetic
  import opened KernelTypes
  import Contacts
  import CushionTables
  import Cushions
  import Friction
  import Pockets
  import CSharp
  import Table
  import Vectors

  // Neither moving nor spinning.
  predicate Still(ball: Ball) requires Table.SaneBall(ball)
  {
    Table.IsInPlay(ball) ==> !Friction.IsGoing(ball.Motion)
  }

  ghost predicate AllStill(balls: Balls) requires Table.AllSane(balls) { forall i :: 0 <= i < Table.Count ==> Still(balls[i]) }

  // All of a ball but the slide's own count.
  predicate Same(a: Ball, b: Ball) { a.Place == b.Place && a.Motion == b.Motion && a.Pocket == b.Pocket }

  lemma StillMeetsNoCushion(place: Vec, cushion: int)
    requires Cushions.Placed(place) && 0 <= cushion < CushionTables.Count
    ensures Cushions.TimeToCushion(place, Vec(0, 0), cushion) == Contacts.Never
  {
    assert Cushions.Closing(Vec(0, 0), cushion) == 0;
  }

  lemma CushionLoop(ball: Ball, number: int, first: Meeting, cushion: int)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && Still(ball) && 0 <= number < Table.Count && 0 <= cushion <= CushionTables.Count && 0 <= first.Time <= Unit
    ensures Table.FirstCushion_Loop1(ball, number, first, first, cushion) == first
    decreases CushionTables.Count - cushion
  {
    if cushion < CushionTables.Count { assert ball.Motion.Velocity == Vec(0, 0); StillMeetsNoCushion(ball.Place, cushion); CushionLoop(ball, number, first, cushion + 1); }
  }

  lemma PairLoop(balls: Balls, number: int, first: Meeting, other: int)
    requires Table.AllSane(balls) && AllStill(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= other <= number && 0 <= first.Time <= Unit
    ensures Table.FirstPair_Loop1(balls, number, first, first, other) == first
    decreases number - other
  {
    if other < number {
      if Table.IsInPlay(balls[other]) {
        assert Still(balls[other]) && Still(balls[number]);
        assert balls[other].Motion.Velocity == Vec(0, 0) == balls[number].Motion.Velocity;
        assert Table.TimeBetween(balls[number], balls[other]) == Contacts.Never;
      }
      PairLoop(balls, number, first, other + 1);
    }
  }

  lemma NoCushion(ball: Ball, number: int, first: Meeting)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && Still(ball) && 0 <= number < Table.Count && 0 <= first.Time <= Unit
    ensures Table.FirstCushion(ball, number, first) == first
  {
    CushionLoop(ball, number, first, 0);
  }

  lemma NoPair(balls: Balls, number: int, first: Meeting)
    requires Table.AllSane(balls) && AllStill(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= first.Time <= Unit
    ensures Table.FirstPair(balls, number, first) == first
  {
    PairLoop(balls, number, first, 0);
  }

  lemma BallsLoop(balls: Balls, left: int, ball: int)
    requires Table.AllSane(balls) && AllStill(balls) && 0 < left <= Unit && 0 <= ball <= Table.Count
    ensures var none := Meeting(left, Contact(ContactKind.None, 0, 0)); Table.First_Loop1(balls, left, none, none, ball) == none
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      var none := Meeting(left, Contact(ContactKind.None, 0, 0));
      assert Table.SaneBall(balls[ball]) && Still(balls[ball]);
      hide *;
      reveal Table.First_Loop1, Table.SaneContact;
      if Table.IsInPlay(balls[ball]) { NoCushion(balls[ball], ball, none); NoPair(balls, ball, none); }
      BallsLoop(balls, left, ball + 1);
    }
  }

  lemma NothingBad(balls: Balls, held: bool, ball: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(balls[i], balls[i])) && 0 <= ball <= Table.Count
    requires !held ==> forall i :: 0 <= i < ball ==> Table.Settled(balls, balls, i)
    ensures Table.HoldBad_Loop1(balls, balls, held, ball) == (held, balls)
    decreases Table.Count - ball
  {
    if ball < Table.Count { assert Table.Stayed(balls[ball], balls[ball]); NothingBad(balls, held, ball + 1); }
  }

  lemma NothingPotted(balls: Balls, log: ContactLog, logged: int, ball: int)
    requires 0 <= logged <= Table.LogSize && 0 <= ball <= Table.Count && Table.AllSane(balls)
    ensures Table.LogPotted_Loop1(balls, balls, log, logged, ball) == (log, logged)
    decreases Table.Count - ball
  {
    if ball < Table.Count { NothingPotted(balls, log, logged, ball + 1); }
  }

  lemma StepAtRest(balls: Balls, boost: Boost, log: ContactLog, logged: int, left: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && AllStill(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit
    ensures Table.Step(balls, boost, log, logged, left) == (0, balls, boost, log, logged)
  {
    var none := Meeting(left, Contact(ContactKind.None, 0, 0));
    NothingFirst(balls, left);
    NothingMoves(balls, left);
    NothingBad(balls, false, 0);
    assert Table.Guard(balls, balls) == (false, balls);
    NothingPotted(balls, log, logged, 0);
    assert Table.LogPotted(balls, balls, log, logged) == (log, logged);
    NothingMet(balls, boost, log, logged);
    Together(balls, boost, log, logged, left, none);
  }
  lemma NothingFirst(balls: Balls, left: int) requires Table.AllSane(balls) && AllStill(balls) && 0 < left <= Unit ensures Table.First(balls, left) == Meeting(left, Contact(ContactKind.None, 0, 0))
  {
    hide *;
    reveal Table.Count;
    BallsLoop(balls, left, 0);
    FirstIsLoop(balls, left);
  }
  lemma {:isolate_assertions} FirstIsLoop(balls: Balls, left: int) requires Table.AllSane(balls) && 0 < left <= Unit
    ensures var none := Meeting(left, Contact(ContactKind.None, 0, 0)); Table.SaneContact(balls, none.Contact) && Table.First(balls, left) == Table.First_Loop1(balls, left, none, none, 0)
  { hide *; reveal Table.First, Table.SaneContact, Table.Count; }
  lemma NothingMoves(balls: Balls, left: int) requires Table.AllSane(balls) && AllStill(balls) && 0 < left <= Unit
    ensures Table.Move(balls, left) == balls && forall i :: 0 <= i < Table.Count ==> Table.MovedBall(balls[i], balls[i])
  {
    var moved := Table.Move(balls, left);
    forall i | 0 <= i < Table.Count ensures moved[i] == balls[i] && Table.MovedBall(balls[i], balls[i]) { assert Still(balls[i]); assert Table.SaneBall(balls[i]); assert Table.Gone(balls[i], left) == balls[i]; }
    assert moved == balls;
  }
  lemma NothingMet(balls: Balls, boost: Boost, log: ContactLog, logged: int) requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize
    ensures Table.Meet(balls, boost, Contact(ContactKind.None, 0, 0), log, logged) == (balls, boost, log, logged) {}
  lemma {:isolate_assertions} Together(balls: Balls, boost: Boost, log: ContactLog, logged: int, left: int, none: Meeting)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit
    requires none == Meeting(left, Contact(ContactKind.None, 0, 0)) && Table.First(balls, left) == none && Table.Move(balls, left) == balls && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(balls[i], balls[i]))
    requires Table.Guard(balls, balls) == (false, balls) && Table.LogPotted(balls, balls, log, logged) == (log, logged) && Table.Meet(balls, boost, none.Contact, log, logged) == (balls, boost, log, logged)
    ensures Table.Step(balls, boost, log, logged, left) == (0, balls, boost, log, logged)
  { hide *; reveal Table.Step, Table.SaneContact, Table.Count, CSharp.Sub32; }

  // The theorem.
  lemma RestIsRest(balls: Balls, boost: Boost, log: ContactLog, logged: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && AllStill(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize
    ensures var after := Table.Tick(balls, boost, log, logged);
      after.1 == boost && after.2 == log && after.3 == logged && AllStill(after.0) && forall i :: 0 <= i < Table.Count ==> Same(balls[i], after.0[i])
  {
    StepAtRest(balls, boost, log, logged, Unit);
    var slowed := Table.Slow(balls);
    assert Table.Tick(balls, boost, log, logged) == (slowed, boost, log, logged);
    forall i | 0 <= i < Table.Count ensures Same(balls[i], slowed[i]) && Still(slowed[i]) { assert Still(balls[i]); assert slowed[i] == Table.Slowed(balls[i]); }
  }
}

// T6: within a step, a ball goes no further than its speed takes it, or into a pocket its path came within reach of.
module NoTeleports {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import CushionTables
  import Friction
  import Pockets
  import Table
  import TableArea

  ghost predicate Near(a: Vec, b: Vec, velocity: Vec) { Within(b.X - a.X, Size(velocity.X)) && Within(b.Y - a.Y, Size(velocity.Y)) }

  // What a step may do to a ball that was in play.
  ghost predicate Short(ball: Ball, after: Ball)
  {
    if Table.IsInPlay(after) then Near(ball.Place, after.Place, ball.Motion.Velocity) else
    0 <= after.Pocket < Pockets.Count && after.Place == Pockets.Centre(after.Pocket) && after.Motion == Table.AtRest(ball.Motion)
      && Pockets.Cushions.Placed(ball.Place)
      && exists to: Vec :: Pockets.Cushions.Placed(to) && Near(ball.Place, to, ball.Motion.Velocity) && Pockets.Catches(after.Pocket, ball.Place, to)
  }

  lemma GoneIsShort(ball: Ball, step: int)
    requires Table.SaneBall(ball) && 0 <= step <= Unit
    ensures Table.IsInPlay(ball) ==> Short(ball, Table.Gone(ball, step))
    ensures !Table.IsInPlay(ball) ==> Table.Gone(ball, step) == ball
  {
    if Table.IsInPlay(ball) && !(ball.Motion.Velocity == Vec(0, 0)) {
      var to := Table.Along(ball.Place, ball.Motion.Velocity, step);
      var pocket := Pockets.Catching(ball.Place, to);
      if pocket != Pockets.None { assert Pockets.Catches(pocket, ball.Place, to) && Near(ball.Place, to, ball.Motion.Velocity); }
    }
  }

  lemma MeetingMovesNothing(balls: Balls, boost: Boost, contact: Contact, log: ContactLog, logged: int, number: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && contact.Kind != ContactKind.Pocket && 0 <= number < Table.Count
    requires contact.Kind != ContactKind.None ==> 0 <= contact.Ball < Table.Count && 0 <= contact.Other < CushionTables.Count && (contact.Kind == ContactKind.Ball ==> contact.Other < contact.Ball)
    ensures var after := Table.Meet(balls, boost, contact, log, logged).0[number];
      after.Place == balls[number].Place && after.Pocket == balls[number].Pocket && (!Table.IsInPlay(balls[number]) ==> after == balls[number])
  {
  }

  // A step, one part after the other.
  ghost predicate Ready(balls: Balls, boost: Boost, logged: int, left: int)
  { Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit }
  lemma InParts(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32) returns (first: Meeting, moved: Balls, held: bool, checked: Balls, noted: ContactLog, count: int32)
    requires Ready(balls, boost, logged, left)
    ensures first == Table.First(balls, left) && 0 <= first.Time <= left && Table.SaneContact(balls, first.Contact) && first.Contact.Kind != ContactKind.Pocket
    ensures moved == Table.Move(balls, first.Time) && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(balls[i], moved[i]))
    ensures (held, checked) == Table.Guard(balls, moved) && Table.AllSane(checked) && Table.AllApart(checked)
    ensures (noted, count) == Table.LogPotted(balls, checked, log, logged) && 0 <= count <= Table.LogSize
    ensures first.Contact.Kind != ContactKind.None ==> 0 <= first.Contact.Ball < Table.Count && 0 <= first.Contact.Other < CushionTables.Count && (first.Contact.Kind == ContactKind.Ball ==> first.Contact.Other < first.Contact.Ball)
    ensures Table.Step(balls, boost, log, logged, left) == (if held then var told := Table.Note(checked, first.Contact, noted, count); (left - first.Time, checked, boost, told.0, told.1)
      else var met := Table.Meet(checked, boost, first.Contact, noted, count); (left - first.Time, met.0, met.1, met.2, met.3))
  {
    first := Table.First(balls, left);
    moved := Table.Move(balls, first.Time);
    assert forall i :: 0 <= i < Table.Count ==> Table.MovedBall(balls[i], moved[i]) by { forall i | 0 <= i < Table.Count ensures Table.MovedBall(balls[i], moved[i]) { assert Table.SaneBall(balls[i]); assert moved[i] == Table.Gone(balls[i], first.Time); } }
    var guarded := Table.Guard(balls, moved);
    held, checked := guarded.0, guarded.1;
    var logs := Table.LogPotted(balls, checked, log, logged);
    noted, count := logs.0, logs.1;
    hide Table.First, Table.Move, Table.Guard, Table.LogPotted, Table.Meet, Table.Note;
  }

  // T6 for a step: the ball `number` before and after it.
  lemma StepIsShort(balls: Balls, boost: Boost, log: ContactLog, logged: int, left: int, number: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit && 0 <= number < Table.Count
    ensures var after := Table.Step(balls, boost, log, logged, left).1[number];
      if Table.IsInPlay(balls[number]) then Short(balls[number], after) else after == balls[number]
  {
    var ball := balls[number];
    assert Table.SaneBall(ball);
    var first, moved, held, checked, log', logged' := InParts(balls, boost, log, logged, left);
    var after := Table.Step(balls, boost, log, logged, left).1[number];
    assert moved[number] == Table.Gone(ball, first.Time) by { MovedTo(balls, first.Time, moved, number); }
    GoneIsShort(ball, first.Time);
    GuardHolds(balls, moved, false, 0, number);
    assert LeftOrHeld(ball, moved[number], checked[number]) by { GuardIsLoop(balls, moved); }
    if held { assert after == checked[number]; } else { MeetingMovesNothing(checked, boost, first.Contact, log', logged', number); }
    ShortStays(ball, moved[number], checked[number], after);
  }
  lemma MovedTo(balls: Balls, time: int32, moved: Balls, number: int) requires Table.AllSane(balls) && 0 <= time <= Unit && 0 <= number < Table.Count && moved == Table.Move(balls, time) ensures moved[number] == Table.Gone(balls[number], time) {}
  lemma GuardIsLoop(before: Balls, after: Balls) requires Table.AllSane(before) && Table.AllApart(before) && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i])) ensures Table.Guard(before, after) == Table.Guard_Loop1(before, after, false, 0) {}
  lemma ShortStays(ball: Ball, moved: Ball, checked: Ball, after: Ball)
    requires Table.SaneBall(ball) && LeftOrHeld(ball, moved, checked) && after.Place == checked.Place && after.Pocket == checked.Pocket && (!Table.IsInPlay(checked) ==> after == checked)
    requires if Table.IsInPlay(ball) then Short(ball, moved) else moved == ball
    ensures if Table.IsInPlay(ball) then Short(ball, after) else after == ball
  {}

  // The guard leaves each ball as it is, or where it was before.
  predicate LeftOrHeld(before: Ball, after: Ball, result: Ball) requires Table.SaneBall(before)
  {
    result == after || (Table.IsInPlay(after) && result == Table.Held(before))
  }

  lemma HoldBadHolds(before: Balls, after: Balls, held: bool, ball: int, number: int)
    requires Table.AllSane(before) && Table.AllApart(before) && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i])) && 0 <= ball <= Table.Count && 0 <= number < Table.Count
    requires !held ==> forall i :: 0 <= i < ball ==> Table.Settled(before, after, i)
    ensures LeftOrHeld(before[number], after[number], Table.HoldBad_Loop1(before, after, held, ball).1[number])
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      assert forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i]) && Pockets.Cushions.Placed(after[i].Place);
      if !Table.Stayed(before[ball], after[ball]) && !Table.IsFine(after, ball) {
        var next := after[ball := Table.Held(before[ball])];
        HoldBadHolds(before, next, true, ball + 1, number);
      } else { HoldBadHolds(before, after, held, ball + 1, number); }
    }
  }

  lemma GuardHolds(before: Balls, after: Balls, held: bool, round: int, number: int)
    requires Table.AllSane(before) && Table.AllApart(before) && (forall i :: 0 <= i < Table.Count ==> Table.MovedBall(before[i], after[i])) && 0 <= round <= Table.Count && 0 <= number < Table.Count
    ensures LeftOrHeld(before[number], after[number], Table.Guard_Loop1(before, after, held, round).1[number])
    decreases Table.Count - round
  {
    if round < Table.Count {
      HoldBadHolds(before, after, false, 0, number);
      var (bad, next) := Table.HoldBad(before, after);
      if bad { GuardHolds(before, next, true, round + 1, number); }
    }
  }
}

// T10: a pocket catches a ball exactly when the ball's path comes within the capture distance of the pocket's centre.
module ExactPockets {
  import opened Arithmetic
  import opened KernelTypes
  import Cushions
  import Pockets
  import Vectors

  // How far a point of the path from `from` to `to` is from the pocket's centre, squared: s is how much of the path is behind it.
  function FarSquared(pocket: int, from: Vec, to: Vec, s: real): real requires 0 <= pocket < Pockets.Count
  {
    var c := Pockets.Centre(pocket);
    var x := from.X as real + s * (to.X - from.X) as real - c.X as real;
    var y := from.Y as real + s * (to.Y - from.Y) as real - c.Y as real;
    x * x + y * y
  }

  const Reach: real := 917504.0   // 14 px

  ghost predicate Passes(pocket: int, from: Vec, to: Vec) requires 0 <= pocket < Pockets.Count
  {
    exists s: real :: 0.0 <= s <= 1.0 && FarSquared(pocket, from, to, s) < Reach * Reach
  }

  // The square of the distance, by the vectors to the centre (c) and along the path (w).
  lemma Expand(cx: real, cy: real, wx: real, wy: real, s: real)
    ensures (s * wx - cx) * (s * wx - cx) + (s * wy - cy) * (s * wy - cy) == (cx * cx + cy * cy) - 2.0 * s * (cx * wx + cy * wy) + s * s * (wx * wx + wy * wy)
  {
    assert (s * wx - cx) * (s * wx - cx) == s * s * (wx * wx) - 2.0 * s * (cx * wx) + cx * cx;
    assert (s * wy - cy) * (s * wy - cy) == s * s * (wy * wy) - 2.0 * s * (cy * wy) + cy * cy;
  }

  lemma Lagrange(cx: int, cy: int, wx: int, wy: int)
    ensures (cx * wy + cy * (-wx)) * (cx * wy + cy * (-wx)) == (cx * cx + cy * cy) * (wx * wx + wy * wy) - (cx * wx + cy * wy) * (cx * wx + cy * wy)
  {
    var p, q := cx * wy, cy * wx;
    assert cx * wy + cy * (-wx) == p - q;
    assert (p - q) * (p - q) == p * p - 2 * (p * q) + q * q;
    var u, v := cx * wx, cy * wy;
    assert (u + v) * (u + v) == u * u + 2 * (u * v) + v * v;
    assert p * q == u * v by { assert (cx * wy) * (cy * wx) == (cx * wx) * (cy * wy); }
    assert p * p == (cx * cx) * (wy * wy); assert q * q == (cy * cy) * (wx * wx);
    assert u * u == (cx * cx) * (wx * wx); assert v * v == (cy * cy) * (wy * wy);
    assert (cx * cx + cy * cy) * (wx * wx + wy * wy) == (cx * cx) * (wx * wx) + (cx * cx) * (wy * wy) + (cy * cy) * (wx * wx) + (cy * cy) * (wy * wy);
  }

  // f(s) = C - 2sA + ssL, in its three cases.
  lemma AtStart(C: real, A: real, L: real, s: real) requires A <= 0.0 && L >= 0.0 && s >= 0.0 ensures C - 2.0 * s * A + s * s * L >= C
  {
    assert s * A <= 0.0; assert s * s >= 0.0; assert (s * s) * L >= 0.0;
  }

  lemma AtEnd(C: real, A: real, L: real, s: real) requires A >= L >= 0.0 && 0.0 <= s <= 1.0 ensures C - 2.0 * s * A + s * s * L >= C - 2.0 * A + L
  {
    var t := 1.0 - s;
    assert C - 2.0 * s * A + s * s * L - (C - 2.0 * A + L) == t * (2.0 * A - (1.0 + s) * L);
    assert (1.0 + s) * L <= 2.0 * L;
    assert t * (2.0 * A - (1.0 + s) * L) >= 0.0;
  }

  lemma SquareIsPositive(x: real) ensures x * x >= 0.0 { if x >= 0.0 { assert x * x >= 0.0; } else { assert x * x == (-x) * (-x); } }

  lemma Between(C: real, A: real, L: real, s: real, R: real) requires L > 0.0
    ensures (C - 2.0 * s * A + s * s * L < R) ==> C * L - A * A < R * L
    ensures s == A / L && C * L - A * A < R * L ==> C - 2.0 * s * A + s * s * L < R
  {
    var f := C - 2.0 * s * A + s * s * L;
    assert f * L == (C * L - A * A) + (s * L - A) * (s * L - A) by {
      assert (s * L - A) * (s * L - A) == (s * s * L) * L - 2.0 * (s * A) * L + A * A;
    }
    SquareIsPositive(s * L - A);
    if f < R { assert f * L < R * L; }
    if s == A / L && C * L - A * A < R * L { assert s * L == A; assert f * L < R * L; if f >= R { assert f * L >= R * L; } }
  }

  lemma PartOf(a: real, b: real) requires 0.0 < a < b ensures 0.0 <= a / b <= 1.0
  {
    var q := a / b;
    assert q * b == a;
    if q < 0.0 { assert q * b < 0.0; }
    if q > 1.0 { var d := q - 1.0; assert d * b > 0.0; assert d * b == q * b - b; }
  }

  function Far(C: real, A: real, L: real, s: real): real { C - 2.0 * s * A + s * s * L }

  // Whether any point of the path is nearer than the root of R, told from its ends and the point beside the centre.
  predicate Told(C: real, A: real, L: real, R: real) { if A <= 0.0 then C < R else if A >= L then C - 2.0 * A + L < R else C * L - A * A < R * L }

  lemma ToldRight(C: real, A: real, L: real, R: real)
    requires L >= 0.0
    ensures Told(C, A, L, R) <==> exists s: real :: 0.0 <= s <= 1.0 && Far(C, A, L, s) < R
  {
    if A <= 0.0 {
      assert Far(C, A, L, 0.0) == C;
      forall s: real | 0.0 <= s <= 1.0 ensures Far(C, A, L, s) >= C { AtStart(C, A, L, s); }
    } else if A >= L {
      assert Far(C, A, L, 1.0) == C - 2.0 * A + L;
      forall s: real | 0.0 <= s <= 1.0 ensures Far(C, A, L, s) >= C - 2.0 * A + L { AtEnd(C, A, L, s); }
    } else {
      forall s: real ensures Far(C, A, L, s) < R ==> C * L - A * A < R * L { Between(C, A, L, s, R); }
      var s := A / L;
      Between(C, A, L, s, R);
      PartOf(A, L);
      assert C * L - A * A < R * L ==> Far(C, A, L, s) < R;
    }
  }

  lemma Real(a: int, b: int) ensures (a * b) as real == a as real * b as real {}

  // The same in whole numbers.
  predicate ToldWhole(C: int, A: int, L: int, R: int) { if A <= 0 then C < R else if A >= L then C - 2 * A + L < R else C * L - A * A < R * L }

  lemma SameTold(C: int, A: int, L: int, R: int)
    ensures ToldWhole(C, A, L, R) <==> Told(C as real, A as real, L as real, R as real)
  {
    Real(C, L); Real(A, A); Real(R, L);
    assert (C * L - A * A) as real == (C * L) as real - (A * A) as real;
  }

  // The kernel's test, by the squares of the vectors.
  lemma TestIsWhole(pocket: int, from: Vec, to: Vec)
    requires Cushions.Placed(from) && Cushions.Placed(to) && 0 <= pocket < Pockets.Count
    ensures var w, c := Vectors.Less(to, from), Vectors.Less(Pockets.Centre(pocket), from);
      Pockets.Catches(pocket, from, to) <==> ToldWhole(c.X * c.X + c.Y * c.Y, c.X * w.X + c.Y * w.Y, w.X * w.X + w.Y * w.Y, Pockets.CaptureSquared)
  {
    var centre := Pockets.Centre(pocket);
    var w, c := Vectors.Less(to, from), Vectors.Less(centre, from);
    var along: int, length: int, far: int, R: int := c.X * w.X + c.Y * w.Y, w.X * w.X + w.Y * w.Y, c.X * c.X + c.Y * c.Y, Pockets.CaptureSquared;
    assert Pockets.Product(c, w) == along && Pockets.LengthSquared(w) == length && Pockets.LengthSquared(c) == far;
    if along <= 0 {
    } else if along >= length {
      var e := Vectors.Less(centre, to);
      assert e.X == c.X - w.X && e.Y == c.Y - w.Y;
      SquareOfDifference(c.X, w.X); SquareOfDifference(c.Y, w.Y);
      assert Pockets.LengthSquared(e) == far - 2 * along + length;
    } else { Beside(c, w, far, along, length); }
  }

  lemma SquareOfDifference(a: int, b: int) ensures (a - b) * (a - b) == a * a - 2 * (a * b) + b * b {}

  lemma Beside(c: Vec, w: Vec, far: int, along: int, length: int)
    requires Within(c.X, 0x400_0000) && Within(c.Y, 0x400_0000) && Within(w.X, 0x400_0000) && Within(w.Y, 0x400_0000)
    requires far == c.X * c.X + c.Y * c.Y && along == c.X * w.X + c.Y * w.Y && length == w.X * w.X + w.Y * w.Y && 0 <= length <= 0x20_0000_0000_0000
    ensures var beside := Pockets.Product(c, Vec(w.Y, -w.X)); beside * beside == far * length - along * along
  {
    Lagrange(c.X, c.Y, w.X, w.Y);
  }

  lemma TestIsTold(pocket: int, from: Vec, to: Vec)
    requires Cushions.Placed(from) && Cushions.Placed(to) && 0 <= pocket < Pockets.Count
    ensures var w, c := Vectors.Less(to, from), Vectors.Less(Pockets.Centre(pocket), from);
      Pockets.Catches(pocket, from, to) <==> Told((c.X * c.X + c.Y * c.Y) as real, (c.X * w.X + c.Y * w.Y) as real, (w.X * w.X + w.Y * w.Y) as real, Reach * Reach)
  {
    var w, c := Vectors.Less(to, from), Vectors.Less(Pockets.Centre(pocket), from);
    TestIsWhole(pocket, from, to);
    SameTold(c.X * c.X + c.Y * c.Y, c.X * w.X + c.Y * w.Y, w.X * w.X + w.Y * w.Y, Pockets.CaptureSquared);
    assert Reach * Reach == Pockets.CaptureSquared as real;
  }

  // The theorem.
  lemma CatchesExactly(pocket: int, from: Vec, to: Vec)
    requires Cushions.Placed(from) && Cushions.Placed(to) && 0 <= pocket < Pockets.Count
    ensures Pockets.Catches(pocket, from, to) <==> Passes(pocket, from, to)
  {
    TestIsTold(pocket, from, to);
    var centre := Pockets.Centre(pocket);
    var w, c := Vectors.Less(to, from), Vectors.Less(centre, from);
    var C, A, L := (c.X * c.X + c.Y * c.Y) as real, (c.X * w.X + c.Y * w.Y) as real, (w.X * w.X + w.Y * w.Y) as real;
    assert L >= 0.0 by { ProductPositive(w.X); ProductPositive(w.Y); }
    ToldRight(C, A, L, Reach * Reach);
    forall s: real ensures FarSquared(pocket, from, to, s) == Far(C, A, L, s) { SameDistance(pocket, from, to, s); }
  }

  lemma ProductPositive(a: int) ensures a * a >= 0 {}

  lemma SameDistance(pocket: int, from: Vec, to: Vec, s: real)
    requires Cushions.Placed(from) && Cushions.Placed(to) && 0 <= pocket < Pockets.Count
    ensures var w, c := Vectors.Less(to, from), Vectors.Less(Pockets.Centre(pocket), from);
      FarSquared(pocket, from, to, s) == Far((c.X * c.X + c.Y * c.Y) as real, (c.X * w.X + c.Y * w.Y) as real, (w.X * w.X + w.Y * w.Y) as real, s)
  {
    var centre := Pockets.Centre(pocket);
    var w, c := Vectors.Less(to, from), Vectors.Less(centre, from);
    var cx, cy, wx, wy := c.X as real, c.Y as real, w.X as real, w.Y as real;
    Expand(cx, cy, wx, wy, s);
    assert from.X as real + s * (to.X - from.X) as real - centre.X as real == s * wx - cx;
    assert from.Y as real + s * (to.Y - from.Y) as real - centre.Y as real == s * wy - cy;
    Real(c.X, c.X); Real(c.Y, c.Y); Real(c.X, w.X); Real(c.Y, w.Y); Real(w.X, w.X); Real(w.Y, w.Y);
  }
}
