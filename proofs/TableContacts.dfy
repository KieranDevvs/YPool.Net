include "Collisions.dfy"
include "Movement.dfy"

// T11 on the table: every contact of two balls that a tick resolves is one the accuracy theorem covers.
module FoundTouching {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Contacts
  import CushionTables
  import Cushions
  import Fix
  import Friction
  import Table
  import Vectors

  ghost predicate Timely(balls: Balls, found: Meeting) requires Table.AllSane(balls)
  {
    found.Contact.Kind == ContactKind.Ball ==>
      0 <= found.Contact.Other < found.Contact.Ball < Table.Count && Table.IsInPlay(balls[found.Contact.Ball]) && Table.IsInPlay(balls[found.Contact.Other])
      && found.Time == Table.TimeBetween(balls[found.Contact.Ball], balls[found.Contact.Other]) && 1 <= found.Time <= Unit
  }

  lemma PairLoop(balls: Balls, number: int32, first: Meeting, best: Meeting, other: int32)
    requires Table.AllSane(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= other <= number && 0 <= best.Time <= first.Time <= Unit
    requires best == first || (1 <= best.Time <= first.Time && best.Contact.Kind == ContactKind.Ball && best.Contact.Ball == number && 0 <= best.Contact.Other < number && Table.IsInPlay(balls[best.Contact.Other]))
    requires Timely(balls, best)
    ensures Timely(balls, Table.FirstPair_Loop1(balls, number, first, best, other))
    decreases number - other
  {
    if other < number {
      if !Table.IsInPlay(balls[other]) { PairLoop(balls, number, first, best, other + 1); }
      else {
        var time := Table.TimeBetween(balls[number], balls[other]);
        PairLoop(balls, number, first, if time <= best.Time then Meeting(time, Contact(ContactKind.Ball, number, other)) else best, other + 1);
      }
    }
  }

  lemma BallsLoop(balls: Balls, left: int32, cushion: Meeting, pair: Meeting, ball: int32)
    requires Table.AllSane(balls) && 0 < left <= Unit && 0 <= ball <= Table.Count
    requires 0 <= cushion.Time <= left && Table.SaneContact(balls, cushion.Contact) && 0 <= pair.Time <= left && Table.SaneContact(balls, pair.Contact)
    requires cushion.Contact.Kind == ContactKind.None ==> cushion.Time == left
    requires cushion.Contact.Kind != ContactKind.Ball && Timely(balls, pair)
    ensures Timely(balls, Table.First_Loop1(balls, left, cushion, pair, ball))
    decreases Table.Count - ball
  {
    if ball < Table.Count {
      if Table.IsInPlay(balls[ball]) {
        var nextCushion, nextPair := Table.FirstCushion(balls[ball], ball, cushion), Table.FirstPair(balls, ball, pair);
        PairLoop(balls, ball, pair, pair, 0);
        BallsLoop(balls, left, nextCushion, nextPair, ball + 1);
      } else { BallsLoop(balls, left, cushion, pair, ball + 1); }
    }
  }

  // The first contact of two balls comes at the time worked out for them.
  lemma FirstIsTimely(balls: Balls, left: int32) requires Table.AllSane(balls) && 0 < left <= Unit ensures Timely(balls, Table.First(balls, left))
  {
    var none := Meeting(left, Contact(ContactKind.None, 0, 0));
    assert Table.First(balls, left) == Table.First_Loop1(balls, left, none, none, 0) && 0 <= none.Time <= left && Table.SaneContact(balls, none.Contact) && 0 <= 0 <= Table.Count;
    assert Timely(balls, none);
    hide *;
    BallsLoop(balls, left, none, none, 0);
  }

  // At that time they have not begun to part, but for a hair: H is how far they close at the start of the step, A the square of
  // the speed they close at.
  lemma NotYetParting(apart: Vec, closing: Vec, t: int32)
    requires Within(apart.X, 0x1000_0000) && Within(apart.Y, 0x1000_0000) && Within(closing.X, Contacts.FastestClosing) && Within(closing.Y, Contacts.FastestClosing)
    requires t == Contacts.TimeToBall(apart, closing) && t <= Unit
    ensures var H, A := apart.X as int * closing.X as int + apart.Y as int * closing.Y as int, closing.X as int * closing.X as int + closing.Y as int * closing.Y as int; H * Unit + A * t <= 4 * Unit * Unit + A
  {
    var a, h := Contacts.Quadratic(closing) as int, Contacts.HalfLinear(apart, closing) as int;
    var H, A := apart.X as int * closing.X as int + apart.Y as int * closing.Y as int, closing.X as int * closing.X as int + closing.Y as int * closing.Y as int;
    assert Contacts.AreClosing(apart, closing) && H < 0 && A >= 0;
    if t == 1 { return; }
    assert t == Contacts.TimeToTouch(apart, closing);
    Rounded(apart, closing, a, h);
    var root := Fix.Root(Contacts.Discriminant(a as int64, h as int64, Contacts.Constant(apart))) as int;
    var n := (-2 * h - root) * Unit;
    InTime(n, a, h, root, t); Later(H, A, a, h, t);
  }
  lemma Rounded(apart: Vec, closing: Vec, a: int, h: int)
    requires Within(apart.X, 0x99_0000) && Within(apart.Y, 0x99_0000) && Within(closing.X, Contacts.FastestClosing) && Within(closing.Y, Contacts.FastestClosing)
    requires a == Contacts.Quadratic(closing) as int && h == Contacts.HalfLinear(apart, closing) as int
    ensures h * Unit <= apart.X as int * closing.X as int + apart.Y as int * closing.Y as int < (h + 2) * Unit
    ensures a * Unit <= closing.X as int * closing.X as int + closing.Y as int * closing.Y as int < (a + 2) * Unit
  { reveal Fix.Times64(); }
  lemma InTime(n: int, a: int, h: int, root: int, t: int) requires a > 0 && root >= 0 && n == (-2 * h - root) * Unit && t == Cut(n, 2 * a) && t > 0 ensures a * t <= -h * Unit
  { CutBounds(n, 2 * a); assert t * (2 * a) <= n; assert t * (2 * a) == 2 * (a * t); }
  lemma Later(H: int, A: int, a: int, h: int, t: int) requires 0 <= t <= Unit && a * t <= -h * Unit && H < (h + 2) * Unit && A < (a + 2) * Unit && A >= 0 ensures H * Unit + A * t <= 4 * Unit * Unit + A
  {
    Mono(H, (h + 2) * Unit, Unit); Mono(A, (a + 2) * Unit, t);
    assert (a + 2) * Unit * t == (a * t + 2 * t) * Unit;
    assert (h + 2) * Unit * Unit == h * Unit * Unit + 2 * Unit * Unit;
  }
}

module TheTablesContacts {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened ThePush
  import opened OneBall
  import opened BothBalls
  import opened FoundTouching
  import Bounces
  import Contacts
  import Fix
  import Friction
  import Pockets
  import Table
  import Vectors
  import TheStrike

  // Where two balls are from one another after `t` of a tick, each rounded down, and how far they still close.
  lemma OneSideMoved(p: int, q: int, v: int, w: int, t: int, after: int)
    requires after == (p + v * t / Unit) - (q + w * t / Unit)
    ensures var e := after * Unit - (p - q) * Unit - (v - w) * t; -Unit < e < Unit
  { assert (v - w) * t == v * t - w * t; }

  lemma StillClosing(x: int, y: int, ux: int, uy: int, t: int, x': int, y': int)
    requires -Unit < x' * Unit - x * Unit - ux * t < Unit && -Unit < y' * Unit - y * Unit - uy * t < Unit
    requires var H, A := x * ux + y * uy, ux * ux + uy * uy; H * Unit + A * t <= 4 * Unit * Unit + A
    ensures (ux * x' + uy * y') * Unit <= 4 * Unit * Unit + ux * ux + uy * uy + (Size(ux) + Size(uy)) * Unit
  {
    var e, f := x' * Unit - x * Unit - ux * t, y' * Unit - y * Unit - uy * t;
    ProductWithin(ux, e, Size(ux), Unit); ProductWithin(uy, f, Size(uy), Unit);
    Turn(ux, x, x', t, e); Turn(uy, y, y', t, f);
    assert (ux * x' + uy * y') * Unit == ux * x' * Unit + uy * y' * Unit;
    assert (x * ux + y * uy) * Unit == x * ux * Unit + y * uy * Unit;
    assert (ux * ux + uy * uy) * t == ux * ux * t + uy * uy * t;
  }
  lemma Turn(u: int, x: int, x': int, t: int, e: int) requires e == x' * Unit - x * Unit - u * t ensures u * x' * Unit == x * u * Unit + u * u * t + u * e
  {
    assert x' * Unit == e + x * Unit + u * t;
    assert u * x' * Unit == u * (x' * Unit);
    assert u * (e + x * Unit + u * t) == u * e + u * (x * Unit) + u * (u * t);
    assert u * (x * Unit) == x * u * Unit; assert u * (u * t) == u * u * t;
  }

  // A hair, against the speed they meet at.
  lemma OnlyAHair(M: int, ux: int, uy: int, L: real, W: real)
    requires L >= 1253376.0 && 0.0 <= W <= 16777216.0 && W * W == (ux * ux + uy * uy) as real && Size(ux) as real <= W && Size(uy) as real <= W
    requires -M * Unit <= 4 * Unit * Unit + ux * ux + uy * uy + (Size(ux) + Size(uy)) * Unit
    ensures NearlyClosing(M, L, W)
  {
    var A, s := ux * ux + uy * uy, Size(ux) + Size(uy);
    var m := (-M) as real;
    assert m * 65536.0 <= 4.0 * 65536.0 * 65536.0 + A as real + s as real * 65536.0;
    RealMono(W, 16777216.0, W);
    assert W * W <= 16777216.0 * W;
    Hair(m, A as real, s as real, W);
    Roomy(m, W, L);
    assert m == -(M as real);
  }
  lemma Hair(m: real, A: real, s: real, W: real) requires m * 65536.0 <= 4.0 * 65536.0 * 65536.0 + A + s * 65536.0 && A <= 16777216.0 * W && s <= 2.0 * W ensures m <= 262144.0 + 258.0 * W {}
  lemma Roomy(m: real, W: real, L: real) requires m <= 262144.0 + 258.0 * W && L >= 1253376.0 && W >= 0.0 ensures m <= L * (W / 4800.0 + 1.0)
  {
    var k := W / 4800.0 + 1.0;
    RealMono(1253376.0, L, k);
    assert 1253376.0 * k >= 261.0 * W + 1253376.0;
  }

  // The step ends with two balls touching, and the guards had nothing to do.
  ghost predicate EndsTouching(balls: Balls, left: int32) requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit
  {
    var first := Table.First(balls, left);
    var after := Table.Move(balls, first.Time);
    first.Contact.Kind == ContactKind.Ball && Table.Guard(balls, after) == (false, after) && 0 <= first.Contact.Other < first.Contact.Ball < Table.Count && Table.Stands(after, first.Contact) && Table.AllSane(after)
  }

  // THE THEOREM: when a step ends with two balls touching, they are as the accuracy theorem has them.
  lemma {:isolate_assertions} EveryPair(balls: Balls, left: int32, L: real, W: real)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit
    requires EndsTouching(balls, left)
    requires var first := Table.First(balls, left); var after := Table.Move(balls, first.Time); var a, b := after[first.Contact.Other], after[first.Contact.Ball];
      IsLength(L, Between(a, b)) && 0.0 <= W && W * W == SpeedSquared(a.Motion.Velocity, b.Motion.Velocity) as real
    ensures var first := Table.First(balls, left); var after := Table.Move(balls, first.Time); var a, b := after[first.Contact.Other], after[first.Contact.Ball];
      var d := Between(a, b); Meets(a.Motion.Velocity, b.Motion.Velocity, d, L, W) && NearlyClosing(Closing(a.Motion.Velocity, b.Motion.Velocity, d), L, W)
  {
    var first := Table.First(balls, left);
    var after := Table.Move(balls, first.Time);
    FirstIsTimely(balls, left);
    var i, j, t := first.Contact.Other, first.Contact.Ball, first.Time;
    var a, b := after[i], after[j];
    assert a == Table.Gone(balls[i], t) && b == Table.Gone(balls[j], t);
    assert Table.AllApart(after) && Table.AllSane(after);
    assert Table.PairApart(a, b);
    TwoGone(balls[j], balls[i], b, a, t, L, W);
  }
  function Between(a: Ball, b: Ball): Vec requires Table.SaneBall(a) && Table.SaneBall(b) { Vectors.Less(b.Place, a.Place) }
  function SpeedSquared(v: Vec, w: Vec): int { (v.X as int - w.X as int) * (v.X as int - w.X as int) + (v.Y as int - w.Y as int) * (v.Y as int - w.Y as int) }

  lemma {:isolate_assertions} TwoGone(ball: Ball, other: Ball, b: Ball, a: Ball, t: int32, L: real, W: real)
    requires Table.SaneBall(ball) && Table.SaneBall(other) && 0 <= t <= Unit && b == Table.Gone(ball, t) && a == Table.Gone(other, t) && Table.IsInPlay(a) && Table.IsInPlay(b)
    requires t == Table.TimeBetween(ball, other) && Table.SaneBall(a) && Table.SaneBall(b) && Table.PairApart(a, b)
    requires IsLength(L, Between(a, b)) && 0.0 <= W && W * W == SpeedSquared(a.Motion.Velocity, b.Motion.Velocity) as real
    ensures var d := Between(a, b); Meets(a.Motion.Velocity, b.Motion.Velocity, d, L, W) && NearlyClosing(Closing(a.Motion.Velocity, b.Motion.Velocity, d), L, W)
  {
    var v, w, d := ball.Motion.Velocity, other.Motion.Velocity, Between(a, b);
    assert a.Motion.Velocity == w && b.Motion.Velocity == v;
    LongEnough(d, L);
    assert Meets(w, v, d, L, W);
    SpeedBetween(w, v, d, L, W);
    var apart, closing := Vectors.Less(ball.Place, other.Place), Vectors.Less(v, w);
    NotYetParting(apart, closing, t);
    GoesTo(ball, t); GoesTo(other, t);
    OneSideMoved(ball.Place.X, other.Place.X, v.X, w.X, t, d.X);
    OneSideMoved(ball.Place.Y, other.Place.Y, v.Y, w.Y, t, d.Y);
    StillClosing(apart.X, apart.Y, closing.X, closing.Y, t, d.X, d.Y);
    var M := Closing(w, v, d);
    assert M == -(closing.X as int * d.X as int + closing.Y as int * d.Y as int) by { Reversed(v.X as int, w.X as int, d.X as int); Reversed(v.Y as int, w.Y as int, d.Y as int); }
    TheStrike.Squares(closing.X); TheStrike.Squares(closing.Y);
    assert IsLength(W, closing);
    SideIsShorter(closing, W);
    OnlyAHair(M, closing.X, closing.Y, L, W);
  }
  lemma Reversed(v: int, w: int, x: int) ensures (w - v) * x == -((v - w) * x) {}
  lemma GoesTo(ball: Ball, t: int32) requires Table.SaneBall(ball) && 0 <= t <= Unit && Table.IsInPlay(Table.Gone(ball, t))
    ensures var after := Table.Gone(ball, t); after.Place.X as int == ball.Place.X as int + ball.Motion.Velocity.X as int * t / Unit && after.Place.Y as int == ball.Place.Y as int + ball.Motion.Velocity.Y as int * t / Unit
  { reveal Fix.Times(); }
  lemma LongEnough(d: Vec, L: real)
    requires Within(d.X, 0x200_0000) && Within(d.Y, 0x200_0000) && Pockets.LengthSquared(d) >= Table.ClosestSquared && IsLength(L, d)
    ensures L >= 1253376.0 && Vectors.Length(d) >= 19 * Unit
  {
    var far := d.X as int * d.X as int + d.Y as int * d.Y as int;
    assert far >= 1253376 * 1253376;
    Whole(1253376, 1253376);
    RealSquares(1253376.0, L);
    LengthIsClose(d, L);
  }
}
