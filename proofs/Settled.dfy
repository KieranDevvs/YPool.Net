include "Kernel.dfy"
// The settle step (T13, T14): how little it moves, and what it never moves.
module Settled {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Settling
  import Table
  import Vectors
  import WholeShot

  // THE THEOREM: it moves no ball more than half a pixel each way, and changes nothing else of any.
  lemma T13_ByHalfAPixel(balls: Balls)
    requires WholeShot.Legal(balls)
    ensures var after := Settling.Settle(balls); WholeShot.Legal(after) && forall i :: 0 <= i < Table.Count ==>
      after[i] == balls[i].(Place := after[i].Place) && Within(after[i].Place.X - balls[i].Place.X, 32768) && Within(after[i].Place.Y - balls[i].Place.Y, 32768)
  {
    var after := Settling.Settle(balls);
    hide Settling.Settle;
    assert Table.OnlyMoved(balls, after) && Settling.AllNear(balls, after);
    forall i | 0 <= i < Table.Count ensures Within(after[i].Place.X - balls[i].Place.X, 32768) && Within(after[i].Place.Y - balls[i].Place.Y, 32768) { assert Settling.IsNear(balls[i].Place, after[i].Place); }
  }

  // No other ball on the table is within 21 pixels of ball i, sideways or up and down.
  predicate Clear(a: Ball, b: Ball) { Table.IsInPlay(a) && Table.IsInPlay(b) ==> Size(a.Place.X - b.Place.X) >= 21 * Unit || Size(a.Place.Y - b.Place.Y) >= 21 * Unit }
  ghost predicate Alone(balls: Balls, i: int) requires 0 <= i < Table.Count { forall j :: 0 <= j < Table.Count && j != i ==> Clear(balls[i], balls[j]) }

  lemma NotTooClose(start: Balls, balls: Balls, i: int, j: int)
    requires WholeShot.Legal(start) && WholeShot.Legal(balls) && Settling.AllNear(start, balls) && 0 <= i < Table.Count && 0 <= j < Table.Count && i != j && Alone(start, i) && Table.OnlyMoved(start, balls)
    ensures !Settling.TooClose(balls[i], balls[j]) && !Settling.TooClose(balls[j], balls[i])
  {
    assert Settling.IsNear(start[i].Place, balls[i].Place) && Settling.IsNear(start[j].Place, balls[j].Place);
    assert Clear(start[i], start[j]);
    assert Table.SaneBall(balls[i]) && Table.SaneBall(balls[j]) && Table.SaneBall(start[i]) && Table.SaneBall(start[j]);
    assert balls[i] == start[i].(Place := balls[i].Place) && balls[j] == start[j].(Place := balls[j].Place);
  }
  lemma From(start: Balls, balls: Balls, first: int32, second: int32, nudged: bool, i: int)
    requires WholeShot.Legal(start) && WholeShot.Legal(balls) && Settling.AllNear(start, balls) && Table.OnlyMoved(start, balls) && 0 <= first < second <= Table.Count && 0 <= i < Table.Count && Alone(start, i)
    ensures Settling.PassFrom_Loop1(start, balls, first, nudged, second).1[i] == balls[i]
    decreases Table.Count - second
  {
    if second < Table.Count {
      if Settling.TooClose(balls[first], balls[second]) {
        if i == first as int { NotTooClose(start, balls, i, second as int); } else if i == second as int { NotTooClose(start, balls, i, first as int); }
        var step := Settling.Step(balls[first].Place, balls[second].Place);
        var one := Settling.Nudge(start, balls, first, Vectors.Back(step));
        var two := Settling.Nudge(start, one, second, step);
        assert one[i] == balls[i] && two[i] == balls[i];
        hide Settling.Nudge, Settling.Step, Settling.TooClose;
        From(start, two, first, second + 1, true, i);
      } else { hide Settling.Nudge, Settling.Step, Settling.TooClose; From(start, balls, first, second + 1, nudged, i); }
    }
  }
  lemma EachFirst(start: Balls, balls: Balls, first: int32, nudged: bool, i: int)
    requires WholeShot.Legal(start) && WholeShot.Legal(balls) && Settling.AllNear(start, balls) && Table.OnlyMoved(start, balls) && 0 <= first <= Table.Count && 0 <= i < Table.Count && Alone(start, i)
    ensures Settling.Pass_Loop1(start, balls, nudged, first).1[i] == balls[i]
    decreases Table.Count - first
  {
    if first < Table.Count {
      From(start, balls, first, first + 1, false, i);
      var (any, next) := Settling.PassFrom(start, balls, first);
      assert next[i] == balls[i];
      hide Settling.PassFrom;
      EachFirst(start, next, first + 1, nudged || any, i);
    }
  }
  lemma EachPass(start: Balls, balls: Balls, pass: int32, i: int)
    requires WholeShot.Legal(start) && WholeShot.Legal(balls) && Settling.AllNear(start, balls) && Table.OnlyMoved(start, balls) && 0 <= pass <= Settling.Passes && 0 <= i < Table.Count && Alone(start, i)
    ensures Settling.Settle_Loop1(balls, start, pass)[i] == balls[i]
    decreases Settling.Passes - pass
  {
    if pass < Settling.Passes {
      EachFirst(start, balls, 0, false, i);
      var (nudged, next) := Settling.Pass(start, balls);
      assert next[i] == balls[i];
      hide Settling.Pass;
      if nudged { EachPass(start, next, pass + 1, i); }
    }
  }
  // THE THEOREM: a ball that has no other within 21 pixels isn't moved at all.
  lemma T13_AloneItStays(balls: Balls, i: int) requires WholeShot.Legal(balls) && 0 <= i < Table.Count && Alone(balls, i) ensures Settling.Settle(balls)[i] == balls[i]
  { EachPass(balls, balls, 0, i); }

  // THE THEOREM: if no two overlap, it changes nothing.
  lemma T13_NothingToMove(balls: Balls)
    requires WholeShot.Legal(balls) && forall i, j :: 0 <= i < j < Table.Count ==> !Settling.TooClose(balls[i], balls[j])
    ensures Settling.Settle(balls) == balls
  { FirstsNone(balls, 0); }
  lemma FromNone(balls: Balls, first: int32, second: int32)
    requires WholeShot.Legal(balls) && 0 <= first < second <= Table.Count && forall i, j :: 0 <= i < j < Table.Count ==> !Settling.TooClose(balls[i], balls[j])
    ensures Settling.PassFrom_Loop1(balls, balls, first, false, second) == (false, balls)
    decreases Table.Count - second
  { if second < Table.Count { assert !Settling.TooClose(balls[first as int], balls[second as int]); hide Settling.TooClose; FromNone(balls, first, second + 1); } }
  lemma FirstsNone(balls: Balls, first: int32)
    requires WholeShot.Legal(balls) && 0 <= first <= Table.Count && forall i, j :: 0 <= i < j < Table.Count ==> !Settling.TooClose(balls[i], balls[j])
    ensures Settling.Pass_Loop1(balls, balls, false, first) == (false, balls)
    decreases Table.Count - first
  { if first < Table.Count { FromNone(balls, first, first + 1); hide Settling.TooClose; FirstsNone(balls, first + 1); } }
}
