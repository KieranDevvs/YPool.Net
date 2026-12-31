include "Kernel.dfy"
include "Passing.dfy"

// The guard against leaving the table has nothing to do in ordinary play either.
// First: where a ball goes that no cushion stops, exactly.
module PastTheEnds {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened NoCushionIsCrossed
  import CushionTables
  import Cushions
  import Contacts
  import Table
  import TheFirst
  import Vectors

  // All but parallel to the long cushion on whose line the jaw's tip lies: it passes the tip.
  predicate Skims(v: Vec, c: int) requires 0 <= c < CushionTables.Count
  { var across := v.X as int * CushionTables.PastX(c) as int + v.Y as int * CushionTables.PastY(c) as int; Size(across) * 1024 <= Size(v.X) || Size(across) * 1024 <= Size(v.Y) }

  // Past an end, by more than 1/64 px; or, all but along the long cushion there, at a tip.
  predicate Past(v: Vec, c: int, along: real) requires 0 <= c < CushionTables.Count
  {
    along < -Hair(c) || along > End(c) + Hair(c) || (CushionTables.TipAt(c) == 0 && along <= Hair(c) && Skims(v, c)) || (CushionTables.TipAt(c) == 1 && along >= End(c) - Hair(c) && Skims(v, c))
  }

  function F(ball: Ball, c: int, at: real): real requires 0 <= c < CushionTables.Count { Front(c, X(ball, at), Y(ball, at)) }
  function A(ball: Ball, c: int, at: real): real requires 0 <= c < CushionTables.Count { Along(c, X(ball, at), Y(ball, at)) }

  // What the kernel's answer says of a cushion up to the moment `at`: the ball is in front of its line, or no further behind than
  // it was, or it crossed the line at `when`, past an end.
  ghost predicate Crosses(ball: Ball, c: int, at: real, when: real) requires 0 <= c < CushionTables.Count
  {
    0.0 <= when <= at && F(ball, c, at) < 0.0 && F(ball, c, at) < F(ball, c, 0.0) && (F(ball, c, when) == 0.0 || (when == 0.0 && F(ball, c, 0.0) <= 0.0)) && Past(ball.Motion.Velocity, c, A(ball, c, when))
  }

  lemma Start(ball: Ball, c: int) requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count
    ensures F(ball, c, 0.0) == Cushions.InFront(ball.Place, c) as real && A(ball, c, 0.0) == Cushions.Along(ball.Place, c) as real
  { Evenly(ball, c, 0.0); assert Cushions.Closing(ball.Motion.Velocity, c) as real * 0.0 == 0.0 && Cushions.Going(ball.Motion.Velocity, c) as real * 0.0 == 0.0; }

  lemma Crossing(ball: Ball, c: int, at: real) returns (crossed: bool, when: real)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0.0 <= at <= 1.0
    requires Cushions.InFront(ball.Place, c) >= -CushionTables.Behind(c)
    requires at * Unit as real <= Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c) as real
    ensures !crossed ==> F(ball, c, at) >= 0.0 || F(ball, c, at) >= F(ball, c, 0.0)
    ensures crossed ==> Crosses(ball, c, at, when)
  {
    var closing, front := Cushions.Closing(ball.Motion.Velocity, c), Cushions.InFront(ball.Place, c);
    var now := F(ball, c, at);
    Start(ball, c);
    Evenly(ball, c, at);
    var gone := closing as real * at;
    assert now == front as real - gone;
    crossed, when := false, 0.0;
    if closing <= 0 { NotTowards(closing, at); return; }
    if front > closing { IsNotThere(front, closing, at); return; }
    if now >= 0.0 { return; }
    var ahead: int32 := if front < 0 then 0 else front;
    var crossing := Cushions.CrossingAt(ball.Place, ball.Motion.Velocity, c, closing, ahead);
    if Cushions.Meets(crossing, ball.Motion.Velocity, c, closing) { InTime(at, Cushions.Fraction(ahead, closing), closing, ahead); return; }
    if at == 0.0 { assert gone == 0.0; return; }
    crossed, when := true, ahead as real / closing as real;
    ItCrosses(ball, c, at, closing, front, ahead, crossing, when);
  }
  lemma ItCrosses(ball: Ball, c: int, at: real, closing: int32, front: int64, ahead: int32, crossing: int64, when: real)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0.0 < at <= 1.0 && closing == Cushions.Closing(ball.Motion.Velocity, c) && front == Cushions.InFront(ball.Place, c)
    requires 0 < closing && front <= closing as int && ahead as int == (if front < 0 then 0 else front as int) && F(ball, c, at) < 0.0 && F(ball, c, at) == front as real - closing as real * at
    requires crossing == Cushions.CrossingAt(ball.Place, ball.Motion.Velocity, c, closing, ahead) && !Cushions.Meets(crossing, ball.Motion.Velocity, c, closing) && when == ahead as real / closing as real
    ensures Crosses(ball, c, at, when)
  {
    When(at, closing as int, front as int, ahead as int, when);
    Start(ball, c);
    Evenly(ball, c, when);
    Positive(closing as real, at);
    var along, going := Cushions.Along(ball.Place, c), Cushions.Going(ball.Motion.Velocity, c);
    var place := A(ball, c, when);
    assert place == along as real + going as real * when;
    CrossesThere(along as int, going as int, closing as int, ahead as int, when, place);
    Turned(when, closing as real);
    assert F(ball, c, when) == front as real - ahead as real;
    if front < 0 { assert when * closing as real == 0.0; NoTime(when, closing as real); }
    ItIsPast(ball, c, closing, crossing, place);
  }
  lemma NoTime(when: real, closing: real) requires when * closing == 0.0 && closing > 0.0 ensures when == 0.0 { if when > 0.0 { Positive(when, closing); } else if when < 0.0 { Positive(-when, closing); assert -when * closing == -(when * closing); } }

  lemma ItIsPast(ball: Ball, c: int, closing: int32, crossing: int64, place: real)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0 < closing <= 0x500_0000 && Within(crossing, 0x200_0000_0000_0000)
    requires place * closing as real == crossing as real && !Cushions.Meets(crossing, ball.Motion.Velocity, c, closing)
    ensures Past(ball.Motion.Velocity, c, place)
  {
    var slack, end := Cushions.SlackAt(c, closing), Cushions.EndAt(c, closing);
    var k := closing as real;
    Product(CushionTables.Slack(c), closing); Product(CushionTables.Length(c) * Unit, closing);
    assert slack as real == Hair(c) * k;
    assert end as real == End(c) * k;
    if !(place < -Hair(c)) && !(place > End(c) + Hair(c)) {
      WithinEnds(Hair(c), End(c), place, k, slack as int, end as int, crossing as int);
      AtTip(ball, c, closing, crossing, slack, end);
      SkimsIt(ball.Motion.Velocity, c);
    }
  }
  lemma WithinEnds(h: real, e: real, place: real, k: real, slack: int, end: int, crossing: int)
    requires k > 0.0 && -h <= place <= e + h && slack as real == h * k && end as real == e * k && crossing as real == place * k
    ensures -slack <= crossing <= end + slack && (crossing <= slack ==> place <= h) && (crossing >= end - slack ==> place >= e - h)
  {
    MonoReal(-h, place, k); MonoReal(place, e + h, k);
    assert -h * k == -(h * k); assert (e + h) * k == e * k + h * k; assert (e - h) * k == e * k - h * k;
    if place > h { Less(h, place, k); }
    if place < e - h { Less(place, e - h, k); }
    assert (-slack) as real == -(slack as real) && (end + slack) as real == end as real + slack as real && (end - slack) as real == end as real - slack as real;
  }
  lemma Less(a: real, b: real, k: real) requires a < b && k > 0.0 ensures a * k < b * k { Positive(b - a, k); assert (b - a) * k == b * k - a * k; }
  lemma AtTip(ball: Ball, c: int, closing: int32, crossing: int64, slack: int64, end: int64)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0 < closing <= 0x500_0000 && Within(crossing, 0x200_0000_0000_0000)
    requires slack == Cushions.SlackAt(c, closing) && end == Cushions.EndAt(c, closing) && !Cushions.Meets(crossing, ball.Motion.Velocity, c, closing) && -slack <= crossing <= end + slack
    ensures ((CushionTables.TipAt(c) == 0 && crossing <= slack) || (CushionTables.TipAt(c) == 1 && crossing >= end - slack)) && Cushions.PassesTip(ball.Motion.Velocity, c)
  {}
  lemma SkimsIt(v: Vec, c: int) requires Within(v.X, 0x40_0000) && Within(v.Y, 0x40_0000) && 0 <= c < CushionTables.Count && Cushions.PassesTip(v, c) ensures Skims(v, c) {}
}
