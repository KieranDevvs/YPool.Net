include "Kernel.dfy"
include "Meeting.dfy"
include "Movement.dfy"
include "Passing.dfy"

// The guard against overlap has nothing to do in ordinary play. However many balls there are, one step brings no pair closer than
// 20 px less 0.08 px, or than it was less 1/350 px. The guard waits until 20 px less 0.875 px.
module PairsStayOff {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Contacts
  import CT = ContactTime
  import Fix
  import KM = Meeting
  import L = ContactTimeResults
  import Sqrt
  import T = ContactTimeTheorems
  import Table
  import TheFirst
  import Vectors

  const Ball: int := 20 * Unit

  // How far apart two places are, squared.
  function Square(a: Vec, b: Vec): int { var x, y := a.X as int - b.X as int, a.Y as int - b.Y as int; x * x + y * y }
  // What a step leaves of a gap, at worst.
  function GapLeft(gap: int): int { if gap - 184 <= Ball - 5123 then gap - 184 else Ball - 5123 }

  // Up to the time a step takes, along the exact way.
  lemma OnTheWay(apart: Vec, closing: Vec, gap: int, t: int)
    requires KM.Seen(apart, closing) && 4096 <= gap <= Ball && KM.Apart(apart, closing, 0, gap)
    requires 0 <= t <= Unit && t <= Contacts.TimeToBall(apart, closing)
    ensures KM.Apart(apart, closing, t, gap - 182) || KM.Apart(apart, closing, t, Ball - 5121)
  {
    var dx, dy, vx, vy := apart.X, apart.Y, closing.X, closing.Y;
    if !KM.Skipped(apart, closing) && !KM.Closing(apart, closing) {
      L.Parting(dx, dy, vx, vy, t);
      Sqrt.SquareMono((gap - 182) * Unit, gap * Unit);
    } else if t <= 1 {
      ShortWay(dx, dy, vx, vy, t, gap);
    } else if KM.Skipped(apart, closing) {
      FarNow(apart, closing);
      KM.NeverLate(apart, closing, Ball, t);
      Sqrt.SquareMono((Ball - 5121) * Unit, (Ball - 4096) * Unit);
    } else {
      KM.NotSeen(apart, closing);
      KM.NeverLate(apart, closing, Ball - 1025, t);
    }
  }
  lemma FarNow(apart: Vec, closing: Vec) requires KM.Seen(apart, closing) && KM.Skipped(apart, closing) ensures KM.Apart(apart, closing, 0, Ball)
  {
    var x, y: int := apart.X, apart.Y;
    assert closing.X * 0 == 0 && closing.Y * 0 == 0;
    if Size(x) >= 25 * Unit { Big(x, y); } else { assert Size(y) >= 25 * Unit; Big(y, x); }
    KM.ScaledUp(x, y, Ball);
  }
  lemma Big(x: int, y: int) requires Size(x) >= 25 * Unit ensures x * x + y * y >= Ball * Ball { SquareMono(Ball, Size(x)); assert Size(x) * Size(x) == x * x; assert y * y >= 0; }
  lemma ShortWay(dx: int, dy: int, vx: int, vy: int, t: int, gap: int)
    requires Within(vx, 128 * Unit) && Within(vy, 128 * Unit) && 182 <= gap && 0 <= t <= 1 && T.Apart(dx, dy, vx, vy, 0, gap)
    ensures T.Apart(dx, dy, vx, vy, t, gap - 182)
  {
    T.SpeedBound(vx, vy);
    assert 32768 * Unit * Unit <= 182 * Unit * (182 * Unit);
    if t == 0 { Sqrt.SquareMono((gap - 182) * Unit, gap * Unit); return; }
    assert vx * 0 == 0 && vy * 0 == 0;
    T.MovedDown(dx * Unit, dy * Unit, vx, vy, gap * Unit, 182 * Unit);
    assert vx * 1 == vx && vy * 1 == vy;
    assert gap * Unit - 182 * Unit == (gap - 182) * Unit;
  }

  // The places it then puts them, rounded down.
  lemma Placed(a: Ball, b: Ball, t: int32, gap: int)
    requires Table.SaneBall(a) && Table.SaneBall(b) && Table.IsInPlay(a) && Table.IsInPlay(b) && 0 <= t <= Unit && t <= Table.TimeBetween(a, b)
    requires 1253376 <= gap <= Ball && Square(a.Place, b.Place) >= gap * gap
    ensures Square(Table.Along(a.Place, a.Motion.Velocity, t), Table.Along(b.Place, b.Motion.Velocity, t)) >= GapLeft(gap) * GapLeft(gap)
  {
    var apart, closing := Vectors.Less(a.Place, b.Place), Vectors.Less(a.Motion.Velocity, b.Motion.Velocity);
    var after, other := Table.Along(a.Place, a.Motion.Velocity, t), Table.Along(b.Place, b.Motion.Velocity, t);
    assert closing.X * 0 == 0 && closing.Y * 0 == 0;
    KM.ScaledUp(apart.X, apart.Y, gap);
    OnTheWay(apart, closing, gap, t);
    var x, y: int := apart.X * Unit + closing.X * t, apart.Y * Unit + closing.Y * t;
    Floors(a.Place.X, b.Place.X, a.Motion.Velocity.X, b.Motion.Velocity.X, t);
    Floors(a.Place.Y, b.Place.Y, a.Motion.Velocity.Y, b.Motion.Velocity.Y, t);
    var far := if KM.Apart(apart, closing, t, gap - 182) then gap - 182 else Ball - 5121;
    Rounded(x, y, after.X as int - other.X as int, after.Y as int - other.Y as int, far);
    if GapLeft(gap) < far - 2 { SquareMono(GapLeft(gap), far - 2); }
  }
  lemma Floors(p: int32, q: int32, v: int32, w: int32, t: int32)
    requires Within(p, 0x400_0000) && Within(q, 0x400_0000) && Within(v, 0x40_0000) && Within(w, 0x40_0000) && 0 <= t <= Unit
    ensures Size((p as int - q as int) * Unit + (v as int - w as int) * t - ((p as int + Fix.Times(v, t)) - (q as int + Fix.Times(w, t))) * Unit) < Unit
  { reveal Fix.Times(); assert (v as int - w as int) * t == v as int * t - w as int * t; }
  lemma Rounded(x: int, y: int, p: int, q: int, far: int)
    requires x * x + y * y >= far * Unit * (far * Unit) && Size(x - p * Unit) < Unit && Size(y - q * Unit) < Unit && far >= 1000
    ensures p * p + q * q >= (far - 2) * (far - 2)
  {
    var s, t := p * Unit - x, q * Unit - y;
    SquareMono(Size(s), Unit); SquareMono(Size(t), Unit);
    assert s * s == Size(s) * Size(s) && t * t == Size(t) * Size(t);
    assert s * s + t * t <= 2 * Unit * (2 * Unit);
    T.MovedDown(x, y, s, t, far * Unit, 2 * Unit);
    assert x + s == p * Unit && y + t == q * Unit;
    assert far * Unit - 2 * Unit == (far - 2) * Unit;
    if p * p + q * q < (far - 2) * (far - 2) { Up(p, q, far - 2); }
  }
  lemma Up(p: int, q: int, d: int) requires p * p + q * q < d * d ensures p * Unit * (p * Unit) + q * Unit * (q * Unit) < d * Unit * (d * Unit)
  { assert p * Unit * (p * Unit) == Unit * Unit * (p * p) && q * Unit * (q * Unit) == Unit * Unit * (q * q) && d * Unit * (d * Unit) == Unit * Unit * (d * d); }

  // Every two balls on the table at least `gap` apart.
  ghost predicate AllBy(balls: Balls, gap: int) { forall i, j :: 0 <= j < i < Table.Count && Table.IsInPlay(balls[i]) && Table.IsInPlay(balls[j]) ==> Square(balls[i].Place, balls[j].Place) >= gap * gap }

  // THE THEOREM for pairs: after the move of a step, all pairs are still that far apart but for 184 (1/350 px), or 20 px less 0.08 px.
  lemma StillBy(balls: Balls, left: int32, gap: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && 1253376 <= gap <= Ball && AllBy(balls, gap)
    ensures AllBy(Table.Move(balls, Table.First(balls, left).Time), GapLeft(gap))
  {
    var time := Table.First(balls, left).Time;
    var moved := Table.Move(balls, time);
    TheFirst.FirstIsFirst(balls, left);
    forall i, j | 0 <= j < i < Table.Count && Table.IsInPlay(moved[i]) && Table.IsInPlay(moved[j]) ensures Square(moved[i].Place, moved[j].Place) >= GapLeft(gap) * GapLeft(gap)
    {
      TwoOfThem(balls, time, i, j, gap);
    }
  }
  lemma TwoOfThem(balls: Balls, time: int32, i: int, j: int, gap: int)
    requires Table.AllSane(balls) && 0 <= time <= Unit && 1253376 <= gap <= Ball && AllBy(balls, gap) && 0 <= j < i < Table.Count && TheFirst.NoBallBefore(balls, i, time)
    requires Table.IsInPlay(Table.Gone(balls[i], time)) && Table.IsInPlay(Table.Gone(balls[j], time)) && Table.IsInPlay(balls[i])
    ensures Square(Table.Gone(balls[i], time).Place, Table.Gone(balls[j], time).Place) >= GapLeft(gap) * GapLeft(gap)
  {
    var a, b := balls[i], balls[j];
    assert Table.SaneBall(a) && Table.SaneBall(b);
    GoneTo(a, time); GoneTo(b, time);
    assert Square(a.Place, b.Place) >= gap * gap;
    assert time <= Table.TimeBetween(a, b);
    Placed(a, b, time, gap);
  }
  lemma GoneTo(ball: Ball, time: int32) requires Table.SaneBall(ball) && 0 <= time <= Unit && Table.IsInPlay(Table.Gone(ball, time)) ensures Table.IsInPlay(ball) && Table.Gone(ball, time).Place == Table.Along(ball.Place, ball.Motion.Velocity, time)
  { reveal Fix.Times(); }

  // So no ball is held for being in another, unless a pair starts the step deeper than 0.872 px.
  lemma NoneTooDeep(balls: Balls, left: int32)
    requires Table.AllSane(balls) && 0 < left <= Unit && AllBy(balls, 1253376 + 184)
    ensures Table.AllApart(Table.Move(balls, Table.First(balls, left).Time))
  {
    hide Table.Move, Table.First;
    StillBy(balls, left, 1253376 + 184);
    var moved := Table.Move(balls, Table.First(balls, left).Time);
    assert GapLeft(1253376 + 184) == 1253376;
    forall i, j | 0 <= i < j < Table.Count ensures Table.PairApart(moved[i], moved[j])
    { FarEnough(moved, i, j); }
  }
  lemma FarEnough(balls: Balls, i: int, j: int) requires AllBy(balls, 1253376) && 0 <= i < j < Table.Count ensures Table.PairApart(balls[i], balls[j])
  {
    if Table.IsInPlay(balls[i]) && Table.IsInPlay(balls[j]) { assert Square(balls[j].Place, balls[i].Place) >= 1253376 * 1253376; }
    hide AllBy;
  }
}
