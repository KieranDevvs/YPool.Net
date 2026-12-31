include "Kernel.dfy"
include "Meeting.dfy"
include "Movement.dfy"

// T5: nothing passes through anything. Within a step every ball goes straight, from where it is, for the time that
// Table.First gives. On all of that way, at every moment of it, no ball crosses a cushion.

module NoCushionIsCrossed {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import CushionTables
  import Cushions
  import Contacts
  import Friction
  import Table
  import TableArea
  import TheFirst
  import Vectors

  // The place on its way at the moment `at`, a part of the tick, exactly.
  opaque function X(ball: Ball, at: real): real { ball.Place.X as real + ball.Motion.Velocity.X as real * at }
  opaque function Y(ball: Ball, at: real): real { ball.Place.Y as real + ball.Motion.Velocity.Y as real * at }

  // How far in front of a cushion's line a place is, and how far along it from its start, in the cushion's own steps.
  opaque function Front(c: int, x: real, y: real): real requires 0 <= c < CushionTables.Count
  { (x - (CushionTables.FromX(c) * Unit) as real) * CushionTables.FacingX(c) as real + (y - (CushionTables.FromY(c) * Unit) as real) * CushionTables.FacingY(c) as real }

  opaque function Along(c: int, x: real, y: real): real requires 0 <= c < CushionTables.Count
  { (x - (CushionTables.FromX(c) * Unit) as real) * CushionTables.AlongX(c) as real + (y - (CushionTables.FromY(c) * Unit) as real) * CushionTables.AlongY(c) as real }

  function End(c: int): real requires 0 <= c < CushionTables.Count { (CushionTables.Length(c) * Unit) as real }
  function Hair(c: int): real requires 0 <= c < CushionTables.Count { CushionTables.Slack(c) as real }

  // Past an end of the cushion, or within 1/64 px of one.
  predicate AtAnEnd(c: int, along: real) requires 0 <= c < CushionTables.Count { along <= Hair(c) || along >= End(c) - Hair(c) }

  // The ball gets behind the cushion's line only by going round an end: when it was last in front, it was there.
  opaque ghost predicate GoesRound(ball: Ball, c: int, at: real) requires 0 <= c < CushionTables.Count
  {
    exists when: real :: 0.0 <= when <= at && Front(c, X(ball, when), Y(ball, when)) <= 0.0 && AtAnEnd(c, Along(c, X(ball, when), Y(ball, when)))
  }

  lemma ThereItGoesRound(ball: Ball, c: int, at: real, when: real)
    requires 0 <= c < CushionTables.Count && 0.0 <= when <= at && Front(c, X(ball, when), Y(ball, when)) <= 0.0 && AtAnEnd(c, Along(c, X(ball, when), Y(ball, when)))
    ensures GoesRound(ball, c, at)
  { reveal GoesRound; }

  lemma Linear(p: real, v: real, q: real, w: real, f: real, g: real, a: real, b: real, at: real)
    ensures (p + v * at - f) * a + (q + w * at - g) * b == (p - f) * a + (q - g) * b + (v * a + w * b) * at
  {
    assert (p + v * at - f) * a == (p - f) * a + v * at * a;
    assert (q + w * at - g) * b == (q - g) * b + w * at * b;
    Swap(v, at, a); Swap(w, at, b);
  }
  lemma Swap(v: real, at: real, a: real) ensures v * at * a == v * a * at {}

  // Along the way both change evenly.
  lemma Evenly(ball: Ball, c: int, at: real)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count
    ensures Front(c, X(ball, at), Y(ball, at)) == Cushions.InFront(ball.Place, c) as real - Cushions.Closing(ball.Motion.Velocity, c) as real * at
    ensures Along(c, X(ball, at), Y(ball, at)) == Cushions.Along(ball.Place, c) as real + Cushions.Going(ball.Motion.Velocity, c) as real * at
  {
    reveal X, Y, Front, Along;
    var p, v := ball.Place, ball.Motion.Velocity;
    var f, g := CushionTables.FromX(c) * Unit, CushionTables.FromY(c) * Unit;
    Whole(p, v, f, g, CushionTables.FacingX(c), CushionTables.FacingY(c), at);
    Whole(p, v, f, g, CushionTables.AlongX(c), CushionTables.AlongY(c), at);
  }

  lemma Whole(p: Vec, v: Vec, f: int, g: int, a: int, b: int, at: real)
    ensures (p.X as real + v.X as real * at - f as real) * a as real + (p.Y as real + v.Y as real * at - g as real) * b as real
      == ((p.X - f) * a + (p.Y - g) * b) as real + (v.X * a + v.Y * b) as real * at
  {
    Linear(p.X as real, v.X as real, p.Y as real, v.Y as real, f as real, g as real, a as real, b as real, at);
    Product(p.X - f, a); Product(p.Y - g, b); Product(v.X, a); Product(v.Y, b);
  }
  lemma Product(a: int, b: int) ensures (a * b) as real == a as real * b as real {}

  // Inside the long cushions, a place behind a cushion's line is past an end of it.
  lemma NoneInside(c: int, x: real, y: real)
    requires 0 <= c < CushionTables.Count
    requires (45 * Unit) as real <= x <= (503 * Unit) as real && (45 * Unit) as real <= y <= (253 * Unit) as real
    requires Front(c, x, y) <= 0.0
    ensures c < 6 ==> Front(c, x, y) == 0.0
    ensures c >= 6 ==> AtAnEnd(c, Along(c, x, y))
  { reveal Front, Along; }

  lemma MonoReal(a: real, b: real, m: real) requires a <= b && m >= 0.0 ensures a * m <= b * m {}
  lemma Positive(a: real, b: real) requires a > 0.0 && b > 0.0 ensures a * b > 0.0 {}
  lemma Turned(a: real, b: real) ensures a * b == b * a {}
  lemma Quotient(a: real, b: real) requires b > 0.0 ensures a / b * b == a ensures 0.0 <= a <= b ==> 0.0 <= a / b <= 1.0
  {
    var q := a / b;
    assert q * b == a;
    if 0.0 <= a <= b { if q < 0.0 { Positive(-q, b); assert -q * b == -(q * b); } if q > 1.0 { Positive(q - 1.0, b); assert (q - 1.0) * b == q * b - b; } }
  }

  // The ball that TimeToCushion lets go on: for all the time that it gives, it stays in front, or goes round an end.
  lemma StaysInFront(ball: Ball, c: int, at: real)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0.0 <= at <= 1.0
    requires Cushions.InFront(ball.Place, c) >= -CushionTables.Behind(c)
    requires at * Unit as real <= Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c) as real
    ensures Front(c, X(ball, at), Y(ball, at)) >= 0.0 || Front(c, X(ball, at), Y(ball, at)) >= Cushions.InFront(ball.Place, c) as real || GoesRound(ball, c, at)
  {
    var closing, front := Cushions.Closing(ball.Motion.Velocity, c), Cushions.InFront(ball.Place, c);
    var now := Front(c, X(ball, at), Y(ball, at));
    Evenly(ball, c, at);
    var gone := closing as real * at;
    assert now == front as real - gone;
    if closing <= 0 { NotTowards(closing, at); assert gone <= 0.0; assert now >= front as real; return; }
    if front > closing { IsNotThere(front, closing, at); assert front as real - gone >= 0.0; assert now >= 0.0; return; }
    var ahead: int32 := if front < 0 then 0 else front;
    var crossing := Cushions.CrossingAt(ball.Place, ball.Motion.Velocity, c, closing, ahead);
    if Cushions.Meets(crossing, ball.Motion.Velocity, c, closing) {
      InTime(at, Cushions.Fraction(ahead, closing), closing, ahead);
    } else if front as real - closing as real * at < 0.0 {
      Round(ball, c, at, closing, front, ahead);
    }
  }

  lemma NotTowards(closing: int, at: real) requires closing <= 0 && at >= 0.0 ensures closing as real * at <= 0.0 { MonoReal(closing as real, 0.0, at); }

  lemma IsNotThere(front: int, closing: int, at: real)
    requires 0 < closing < front && 0.0 <= at <= 1.0
    ensures front as real - closing as real * at >= 0.0
  {
    MonoReal(at, 1.0, closing as real); Turned(at, closing as real);
  }

  // A place strictly between two others, all times the same number.
  lemma Between(low: real, place: real, high: real, m: real) requires low < place < high && m > 0.0 ensures low * m < place * m < high * m
  {
    Positive(place - low, m); Positive(high - place, m);
    assert (place - low) * m == place * m - low * m && (high - place) * m == high * m - place * m;
  }

  lemma InTime(at: real, time: int, closing: int, ahead: int)
    requires at * Unit as real <= time as real && closing > 0 && time * closing <= ahead * Unit
    ensures closing as real * at <= ahead as real
  {
    MonoReal(at * Unit as real, time as real, closing as real);
    Product(time, closing); Product(ahead, Unit);
    Swap(at, Unit as real, closing as real);
    assert closing as real * at * Unit as real <= ahead as real * Unit as real;
  }

  lemma InOrder(hair: real, place: real, last: real, m: real, slack: int, crossing: int, end: int)
    requires hair < place < last - hair && m > 0.0
    requires slack as real == hair * m && crossing as real == place * m && end as real == last * m
    ensures slack < crossing < end - slack
  {
    Between(hair, place, last - hair, m);
    assert (last - hair) * m == last * m - hair * m;
    assert (end - slack) as real == end as real - slack as real;
  }

  // A crossing well between the ends is one the kernel counts.
  lemma Apart(crossing: int64, slack: int64, end: int64, ball: Ball, c: int, closing: int32)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0 < closing <= 0x500_0000 && Within(crossing, 0x200_0000_0000_0000)
    requires slack == Cushions.SlackAt(c, closing) && end == Cushions.EndAt(c, closing) && slack < crossing < end - slack
    ensures Cushions.Meets(crossing, ball.Motion.Velocity, c, closing)
  {}

  // It crosses the line when `ahead` is gone; that is at an end.
  lemma Round(ball: Ball, c: int, at: real, closing: int32, front: int64, ahead: int32)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0.0 <= at <= 1.0
    requires closing == Cushions.Closing(ball.Motion.Velocity, c) && front == Cushions.InFront(ball.Place, c) && ahead as int == (if front < 0 then 0 else front as int)
    requires 0 < closing && front <= closing as int && front as real - closing as real * at < 0.0
    requires !Cushions.Meets(Cushions.CrossingAt(ball.Place, ball.Motion.Velocity, c, closing, ahead), ball.Motion.Velocity, c, closing)
    ensures GoesRound(ball, c, at)
  {
    var when := ahead as real / closing as real;
    When(at, closing as int, front as int, ahead as int, when);
    Evenly(ball, c, when);
    var along, going := Cushions.Along(ball.Place, c), Cushions.Going(ball.Motion.Velocity, c);
    var place := Along(c, X(ball, when), Y(ball, when));
    assert place == along as real + going as real * when;
    var crossing := Cushions.CrossingAt(ball.Place, ball.Motion.Velocity, c, closing, ahead);
    CrossesThere(along as int, going as int, closing as int, ahead as int, when, place);
    assert crossing as int == along as int * closing as int + going as int * ahead as int;
    if !AtAnEnd(c, place) { NotBetween(ball, c, closing, crossing, place); }
    ThereItGoesRound(ball, c, at, when);
  }

  lemma When(at: real, closing: int, front: int, ahead: int, when: real)
    requires 0 < closing && front <= closing && ahead == (if front < 0 then 0 else front) && 0.0 <= at && front as real - closing as real * at < 0.0
    requires when == ahead as real / closing as real
    ensures 0.0 <= when <= at && when * closing as real == ahead as real && front as real - closing as real * when <= 0.0
  {
    Quotient(ahead as real, closing as real); Turned(when, closing as real);
    if when > at { MonoReal(at, when, closing as real); Turned(at, closing as real); if front < 0 { Positive(when, closing as real); } assert false; }
  }

  // `closing` times that place is the crossing the kernel works out.
  lemma CrossesThere(along: int, going: int, closing: int, ahead: int, when: real, place: real)
    requires when * closing as real == ahead as real && place == along as real + going as real * when
    ensures place * closing as real == (along * closing + going * ahead) as real
  {
    Product(along, closing); Product(going, ahead);
    assert place * closing as real == along as real * closing as real + going as real * when * closing as real;
    assert going as real * when * closing as real == going as real * (when * closing as real);
  }

  lemma NotBetween(ball: Ball, c: int, closing: int32, crossing: int64, place: real)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count && 0 < closing <= 0x500_0000 && Within(crossing, 0x200_0000_0000_0000)
    requires place * closing as real == crossing as real && !AtAnEnd(c, place)
    ensures Cushions.Meets(crossing, ball.Motion.Velocity, c, closing)
  {
    var slack, end := Cushions.SlackAt(c, closing), Cushions.EndAt(c, closing);
    Product(CushionTables.Slack(c), closing); Product(CushionTables.Length(c) * Unit, closing);
    assert slack as real == Hair(c) * closing as real;
    assert end as real == End(c) * closing as real;
    InOrder(Hair(c), place, End(c), closing as real, slack as int, crossing as int, end as int);
    Apart(crossing, slack, end, ball, c, closing);
  }

  // T41 for cushions, none made up: when the kernel says a ball meets a cushion, it goes towards it, is on its line then (short of
  // it by less than it goes in a 65,536th of a tick, or as far behind as it was, 1/8 px at most), and is between its ends, or
  // within 1/64 px of one.
  lemma NoneIsMadeUp(ball: Ball, c: int)
    requires Table.SaneBall(ball) && 0 <= c < CushionTables.Count
    requires Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c) != Contacts.Never
    ensures var time, front, closing := Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c), Cushions.InFront(ball.Place, c), Cushions.Closing(ball.Motion.Velocity, c);
      0 <= time <= Unit && closing > 0
      && (front >= 0 ==> 0 <= front * Unit - closing * time < closing) && (front < 0 ==> time == 0 && front >= -CushionTables.Behind(c))
      && var ahead: int32 := if front < 0 then 0 else front;
        var crossing := Cushions.CrossingAt(ball.Place, ball.Motion.Velocity, c, closing, ahead);
        -(CushionTables.Slack(c) * closing) <= crossing <= CushionTables.Length(c) * Unit * closing + CushionTables.Slack(c) * closing
  {
    var front, closing := Cushions.InFront(ball.Place, c), Cushions.Closing(ball.Motion.Velocity, c);
    var ahead: int32 := if front < 0 then 0 else front;
    var time := Cushions.Fraction(ahead, closing);
    assert Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c) == time;
    assert time * closing <= ahead * Unit < time * closing + closing;
    if front < 0 && time > 0 { Mono(1, time, closing); }
  }

  // A ball whose whole way lies inside the long cushions: the kernel looks at no cushion for it, and need not.
  lemma InsideStaysInFront(ball: Ball, c: int, at: real)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && TheFirst.Inside(ball) && 0 <= c < CushionTables.Count && 0.0 <= at <= 1.0
    ensures Front(c, X(ball, at), Y(ball, at)) >= 0.0 || GoesRound(ball, c, at)
  {
    var x, y := X(ball, at), Y(ball, at);
    StaysAmid(ball, at);
    if Front(c, x, y) < 0.0 {
      NoneInside(c, x, y);
      ThereItGoesRound(ball, c, at, at);
    }
  }

  lemma StaysAmid(ball: Ball, at: real)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && TheFirst.Inside(ball) && 0.0 <= at <= 1.0
    ensures (45 * Unit) as real <= X(ball, at) <= (503 * Unit) as real && (45 * Unit) as real <= Y(ball, at) <= (253 * Unit) as real
  {
    var p, v := ball.Place, ball.Motion.Velocity;
    var x, y, vx, vy: int := p.X, p.Y, v.X, v.Y;
    assert X(ball, at) == x as real + vx as real * at && Y(ball, at) == y as real + vy as real * at by { reveal X, Y; }
    EndsAmid(ball);
    InReals(x, vx, 45 * Unit, 503 * Unit, at);
    InReals(y, vy, 45 * Unit, 253 * Unit, at);
  }
  lemma EndsAmid(ball: Ball)
    requires Table.SaneBall(ball) && Table.IsInPlay(ball) && TheFirst.Inside(ball)
    ensures var p, v := ball.Place, ball.Motion.Velocity;
      45 * Unit <= p.X <= 503 * Unit && 45 * Unit <= p.Y <= 253 * Unit && 45 * Unit <= p.X as int + v.X as int <= 503 * Unit && 45 * Unit <= p.Y as int + v.Y as int <= 253 * Unit
  {
    var p, v := ball.Place, ball.Motion.Velocity;
    assert TableArea.Inside(p, 0) && TableArea.Inside(Vectors.Add(p, v), 0);
    assert Cushions.Placed(p) && Friction.Sound(ball.Motion);
    assert Within(v.X, 0x40_0000) && Within(v.Y, 0x40_0000);
    assert Vectors.Add(p, v) == Vec(p.X + v.X, p.Y + v.Y);
    assert TableArea.Left == 45 * Unit && TableArea.Right == 503 * Unit && TableArea.Top == 45 * Unit && TableArea.Bottom == 253 * Unit;
  }
  lemma InReals(p: int, v: int, low: int, high: int, at: real)
    requires low <= p <= high && low <= p + v <= high && 0.0 <= at <= 1.0
    ensures low as real <= p as real + v as real * at <= high as real
  {
    assert (p + v) as real == p as real + v as real;
    Amid(p as real, v as real, low as real, high as real, at);
  }

  lemma Amid(p: real, v: real, low: real, high: real, at: real)
    requires low <= p <= high && low <= p + v <= high && 0.0 <= at <= 1.0
    ensures low <= p + v * at <= high
  {
    Mixed(low, p, p + v, 1.0 - at, at); Mixed(-high, -p, -p - v, 1.0 - at, at);
    assert p * (1.0 - at) + (p + v) * at == p + v * at;
    assert -p * (1.0 - at) + (-p - v) * at == -p - v * at;
  }
  // Two numbers no less than a third, mixed.
  lemma Mixed(low: real, a: real, b: real, m: real, n: real)
    requires low <= a && low <= b && m >= 0.0 && n >= 0.0 && m + n == 1.0
    ensures low <= a * m + b * n
  {
    MonoReal(low, a, m); MonoReal(low, b, n);
    assert low * m + low * n == low * (m + n);
  }

  // THE THEOREM for cushions: on its way through a step a ball that is in front of a cushion (or within 1/8 px of its line)
  // gets no further behind it, at any moment, except round an end of it.
  lemma NoneIsCrossed(balls: Balls, left: int32, number: int, c: int, at: real)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= c < CushionTables.Count
    requires Cushions.InFront(balls[number].Place, c) >= -CushionTables.Behind(c)
    requires 0.0 <= at && at * Unit as real <= Table.First(balls, left).Time as real
    ensures var ball := balls[number]; var front := Front(c, X(ball, at), Y(ball, at));
      front >= 0.0 || front >= Cushions.InFront(ball.Place, c) as real || GoesRound(ball, c, at)
  {
    var ball, time := balls[number], Table.First(balls, left).Time;
    TheFirst.FirstIsFirst(balls, left);
    assert TheFirst.NoCushionBefore(ball, time);
    assert at <= 1.0;
    if TheFirst.Inside(ball) { InsideStaysInFront(ball, c, at); }
    else {
      assert time <= Cushions.TimeToCushion(ball.Place, ball.Motion.Velocity, c);
      StaysInFront(ball, c, at);
    }
  }
}

// The same for two balls.
module NoBallIsCrossed {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Contacts
  import KM = Meeting
  import T = ContactTimeTheorems
  import Pockets
  import Table
  import TheFirst
  import Vectors

  // How far apart two balls are, squared, when `t` 65,536ths of a tick have gone by, in 65,536ths of the steps they are
  // measured in.
  opaque function ApartSquared(a: Ball, b: Ball, t: int): int
  {
    var x, y := (a.Place.X - b.Place.X) * Unit + (a.Motion.Velocity.X - b.Motion.Velocity.X) * t, (a.Place.Y - b.Place.Y) * Unit + (a.Motion.Velocity.Y - b.Motion.Velocity.Y) * t;
    x * x + y * y
  }

  // THE THEOREM for pairs: on their way through a step, two balls that are `gap` apart at its start (20 px is as much as
  // counts) are never closer than that less 1/16 px, at any 65,536th of a tick.
  lemma NoneIsCrossed(balls: Balls, left: int32, number: int, other: int, gap: int, t: int)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= other < number < Table.Count && Table.IsInPlay(balls[number]) && Table.IsInPlay(balls[other])
    requires 4096 <= gap <= 20 * Unit && ApartSquared(balls[number], balls[other], 0) >= gap * Unit * (gap * Unit)
    requires 0 <= t <= Table.First(balls, left).Time
    ensures ApartSquared(balls[number], balls[other], t) >= (gap - 4096) * Unit * ((gap - 4096) * Unit)
  {
    var a, b := balls[number], balls[other];
    TheFirst.FirstIsFirst(balls, left);
    assert TheFirst.NoBallBefore(balls, number, Table.First(balls, left).Time);
    assert t <= Table.TimeBetween(a, b);
    OnePair(a, b, gap, t);
  }

  lemma OnePair(a: Ball, b: Ball, gap: int, t: int)
    requires Table.SaneBall(a) && Table.SaneBall(b) && 4096 <= gap <= 20 * Unit && ApartSquared(a, b, 0) >= gap * Unit * (gap * Unit)
    requires 0 <= t <= Unit && t <= Table.TimeBetween(a, b)
    ensures ApartSquared(a, b, t) >= (gap - 4096) * Unit * ((gap - 4096) * Unit)
  {
    var apart, closing := Vectors.Less(a.Place, b.Place), Vectors.Less(a.Motion.Velocity, b.Motion.Velocity);
    assert Table.TimeBetween(a, b) == Contacts.TimeToBall(apart, closing);
    SameDistance(a, b, 0); SameDistance(a, b, t);
    KM.NeverLate(apart, closing, gap, t);
  }

  lemma SameDistance(a: Ball, b: Ball, t: int)
    requires Table.SaneBall(a) && Table.SaneBall(b)
    ensures ApartSquared(a, b, t) == T.DistSq(a.Place.X - b.Place.X, a.Place.Y - b.Place.Y, a.Motion.Velocity.X - b.Motion.Velocity.X, a.Motion.Velocity.Y - b.Motion.Velocity.Y, t)
  { reveal ApartSquared; }

  // From a legal table that is 19 1/16 px: they never pass through one another.
  lemma NeverThroughEachOther(balls: Balls, left: int32, number: int, other: int, t: int)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit && 0 <= other < number < Table.Count && Table.IsInPlay(balls[number]) && Table.IsInPlay(balls[other])
    requires 0 <= t <= Table.First(balls, left).Time
    ensures ApartSquared(balls[number], balls[other], t) >= 1249280 * Unit * (1249280 * Unit)
  {
    var a, b := balls[number], balls[other];
    assert Table.PairApart(b, a) && Table.SaneBall(a) && Table.SaneBall(b);
    AtTheStart(a, b);
    NoneIsCrossed(balls, left, number, other, 1253376, t);
  }

  lemma AtTheStart(a: Ball, b: Ball)
    requires Table.SaneBall(a) && Table.SaneBall(b) && Table.IsInPlay(a) && Table.IsInPlay(b) && Table.PairApart(b, a)
    ensures ApartSquared(a, b, 0) >= 1253376 * Unit * (1253376 * Unit)
  {
    var x: int, y: int := a.Place.X - b.Place.X, a.Place.Y - b.Place.Y;
    assert x * x + y * y >= 1253376 * 1253376;
    Scaled(x, y, 1253376);
    reveal ApartSquared;
  }

  lemma Scaled(x: int, y: int, d: int) requires x * x + y * y >= d * d ensures x * Unit * (x * Unit) + y * Unit * (y * Unit) >= d * Unit * (d * Unit)
  {
    assert x * Unit * (x * Unit) == Unit * Unit * (x * x) && y * Unit * (y * Unit) == Unit * Unit * (y * y) && d * Unit * (d * Unit) == Unit * Unit * (d * d);
  }
}
