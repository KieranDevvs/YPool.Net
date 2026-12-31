include "TableContacts.dfy"

// T12 for two balls: together they carry at most 4/5 of what they did, and a fixed allowance for rounding of 0.086 (px a
// tick) squared. So two balls that carry over 0.43 of those never gain any. (The formula itself leaves them 0.718.)
module NoEnergyFromPairs {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened ThePush
  import opened OneBall
  import opened BothBalls
  import Bounces
  import Friction
  import Vectors

  opaque function Square(x: real): real { x * x }
  function SquareSum(v: Vec): int { v.X as int * v.X as int + v.Y as int * v.Y as int }
  const Allowance: int := 369098752

  // The exact push along the line between the balls: gx, gy. What it takes from the one, along how they close, is its own length
  // squared; that is why the exact exchange keeps the energy.
  lemma PushSquared(x: int, y: int, ux: int, uy: int, L: real, gx: real, gy: real)
    requires L > 0.0 && L * L == (x * x + y * y) as real && var M := ux * x + uy * y; gx == Given(x, M, L) && gy == Given(y, M, L)
    ensures gx * ux as real + gy * uy as real == gx * gx + gy * gy
  {
    var M := ux * x + uy * y;
    var p, q, c := Part(x, L), Part(y, L), Part(M, L);
    var X, Y, U, V := x as real, y as real, ux as real, uy as real;
    reveal Given;
    BackAgain(X, L, p); BackAgain(Y, L, q); BackAgain(M as real, L, c);
    Whole(x, x); Whole(y, y); Whole(ux, x); Whole(uy, y);
    Unit2(p, q, L, X, Y);
    assert U * X + V * Y == c * L;
    TheirClosing(U, V, X, Y, p, q, c, L);
    Pushes(p, q, c, U, V);
  }
  lemma TheirClosing(U: real, V: real, X: real, Y: real, p: real, q: real, c: real, L: real) requires L > 0.0 && X == p * L && Y == q * L && U * X + V * Y == c * L ensures U * p + V * q == c
  {
    var s := U * p + V * q;
    assert s * L == c * L by { assert U * (p * L) == U * p * L; assert V * (q * L) == V * q * L; }
    if s < c { RealLess(s, c, L); } else if s > c { RealLess(c, s, L); }
  }
  lemma Pushes(p: real, q: real, c: real, U: real, V: real) requires p * p + q * q == 1.0 && U * p + V * q == c ensures p * c * U + q * c * V == p * c * (p * c) + q * c * (q * c)
  {
    assert p * c * U + q * c * V == c * (U * p + V * q) by { assert p * c * U == c * (U * p); assert q * c * V == c * (V * q); }
    assert p * c * (p * c) + q * c * (q * c) == c * c * (p * p + q * q) by { assert p * c * (p * c) == c * c * (p * p); assert q * c * (q * c) == c * c * (q * q); }
  }

  lemma Exchange(vx: real, vy: real, wx: real, wy: real, gx: real, gy: real)
    requires gx * (vx - wx) + gy * (vy - wy) == gx * gx + gy * gy
    ensures Square(vx - gx) + Square(vy - gy) + Square(wx + gx) + Square(wy + gy) == Square(vx) + Square(vy) + Square(wx) + Square(wy)
  {
    reveal Square;
    Opened(vx, -gx); Opened(vy, -gy); Opened(wx, gx); Opened(wy, gy);
    assert gx * (vx - wx) == vx * gx - wx * gx; assert gy * (vy - wy) == vy * gy - wy * gy;
  }
  lemma Opened(a: real, b: real) ensures (a + b) * (a + b) == a * a + 2.0 * (a * b) + b * b {}

  // A number within D of k * e, squared.
  lemma OneError(got: real, exact: real, D: real) requires Among(got - exact, D) && D >= 0.0 ensures Square(got) <= 1.1 * Square(exact) + 11.0 * Square(D)
  {
    reveal Square;
    var e := got - exact;
    Opened(exact, e);
    var f := exact - 10.0 * e;
    assert f * f >= 0.0;
    Opened(exact, -10.0 * e);
    assert exact * (-10.0 * e) == -10.0 * (exact * e);
    assert (-10.0 * e) * (-10.0 * e) == 100.0 * (e * e);
    assert e * e <= D * D by { Sq(e, D); }
  }
  lemma Sq(e: real, D: real) requires Among(e, D) ensures e * e <= D * D { var s := if e >= 0.0 then e else -e; assert s * s == e * e; RealMono(s, D, s); RealMono(s, D, D); }

  lemma KeptSquare(v: int, g: real) ensures Square(Lasts(v, g)) <= 0.7182 * Square(v as real - g)
  {
    reveal Lasts, Square;
    var x := v as real - g;
    var k := 55536.0 / 65536.0;
    assert Lasts(v, g) == k * x;
    assert (k * x) * (k * x) == k * k * (x * x);
    assert x * x >= 0.0;
    assert k * k <= 0.7182;
    RealMono(k * k, 0.7182, x * x);
  }

  // The error, against what they carried: W, the speed between them, squared is no more than twice it.
  lemma ErrorSquared(W: real, S: real) requires 0.0 <= W && W * W <= 2.0 * S ensures 44.0 * Square(W / 512.0 + 2048.0) <= 0.001 * S + 369098752.0
  {
    reveal Square;
    var a := W / 512.0;
    Opened(a, 2048.0);
    var f := a - 2048.0;
    assert f * f >= 0.0;
    Opened(a, -2048.0);
    assert a * a == W * W / 262144.0;
  }

  lemma Between2(v: Vec, w: Vec) ensures var a, b := v.X as int - w.X as int, v.Y as int - w.Y as int; a * a + b * b <= 2 * (SquareSum(v) + SquareSum(w))
  { Doubled(v.X, w.X); Doubled(v.Y, w.Y); }
  lemma Doubled(p: int, q: int) ensures (p - q) * (p - q) <= 2 * (p * p + q * q) { assert (p + q) * (p + q) >= 0; assert (p - q) * (p - q) + (p + q) * (p + q) == 2 * (p * p + q * q); }

  lemma TheExact(v: Vec, w: Vec, d: Vec, L: real, W: real, gx: real, gy: real)
    requires Meets(v, w, d, L, W) && gx == Given(d.X, Closing(v, w, d), L) && gy == Given(d.Y, Closing(v, w, d), L)
    ensures Square(v.X as real - gx) + Square(v.Y as real - gy) + Square(w.X as real + gx) + Square(w.Y as real + gy) == Square(v.X as real) + Square(v.Y as real) + Square(w.X as real) + Square(w.Y as real)
  {
    var ux, uy := v.X as int - w.X as int, v.Y as int - w.Y as int;
    PushSquared(d.X, d.Y, ux, uy, L, gx, gy);
    assert ux as real == v.X as real - w.X as real && uy as real == v.Y as real - w.Y as real;
    Exchange(v.X as real, v.Y as real, w.X as real, w.Y as real, gx, gy);
  }
  lemma TheError(v: Vec, w: Vec, d: Vec, L: real, W: real, S: real) requires Meets(v, w, d, L, W) && S == (SquareSum(v) + SquareSum(w)) as real
    ensures 44.0 * Square(W / 512.0 + 2048.0) <= 0.001 * S + 369098752.0
  { Between2(v, w); ErrorSquared(W, S); }

  // THE THEOREM.
  lemma {:isolate_assertions} PairsAddNone(a: Motion, b: Motion, d: Vec, factor: int32, L: real, W: real)
    requires Friction.Sound(a) && Friction.Sound(b) && 0 <= factor <= 3 * Unit && Meets(a.Velocity, b.Velocity, d, L, W)
    requires var M := Closing(a.Velocity, b.Velocity, d); NearlyClosing(M, L, W) && Moderate(a.Velocity, d, M, L) && Moderate(b.Velocity, Vectors.Back(d), M, L)
    ensures var (p, q) := Bounces.Pair(a, b, d, false, false, factor); 5 * (SquareSum(p.Velocity) + SquareSum(q.Velocity)) <= 4 * (SquareSum(a.Velocity) + SquareSum(b.Velocity)) + 5 * Allowance
  {
    var v, w := a.Velocity, b.Velocity;
    var M := Closing(v, w, d);
    var gx, gy := Given(d.X, M, L), Given(d.Y, M, L);
    var (p, q) := Bounces.Pair(a, b, d, false, false, factor);
    PairIsClose(a, b, d, factor, L, W);
    TheExact(v, w, d, L, W, gx, gy);
    var D, S := W / 512.0 + 2048.0, (SquareSum(v) + SquareSum(w)) as real;
    TheError(v, w, d, L, W, S);
    Four(p.Velocity, q.Velocity, v, w, gx, gy, D, S);
  }
  lemma Four(p: Vec, q: Vec, v: Vec, w: Vec, gx: real, gy: real, D: real, S: real)
    requires D >= 0.0 && Near(p.X, Lasts(v.X, gx), D) && Near(p.Y, Lasts(v.Y, gy), D) && Near(q.X, Lasts(w.X, -gx), D) && Near(q.Y, Lasts(w.Y, -gy), D)
    requires S == (SquareSum(v) + SquareSum(w)) as real && 44.0 * Square(D) <= 0.001 * S + 369098752.0
    requires Square(v.X as real - gx) + Square(v.Y as real - gy) + Square(w.X as real + gx) + Square(w.Y as real + gy) == Square(v.X as real) + Square(v.Y as real) + Square(w.X as real) + Square(w.Y as real)
    ensures 5 * (SquareSum(p) + SquareSum(q)) <= 4 * (SquareSum(v) + SquareSum(w)) + 5 * Allowance
  {
    OneError(p.X as real, Lasts(v.X, gx), D); OneError(p.Y as real, Lasts(v.Y, gy), D); OneError(q.X as real, Lasts(w.X, -gx), D); OneError(q.Y as real, Lasts(w.Y, -gy), D);
    KeptSquare(v.X, gx); KeptSquare(v.Y, gy); KeptSquare(w.X, -gx); KeptSquare(w.Y, -gy);
    Known(p); Known(q); Known(v); Known(w);
    assert Square(p.X as real) + Square(p.Y as real) + Square(q.X as real) + Square(q.Y as real) <= 0.8 * S + 369098752.0;
  }
  lemma Known(v: Vec) ensures Square(v.X as real) + Square(v.Y as real) == SquareSum(v) as real && SquareSum(v) >= 0 { reveal Square; Whole(v.X as int, v.X as int); Whole(v.Y as int, v.Y as int); }
}

// T12 for every contact of two balls a tick resolves on the table, away from the break's extra power.
module NoEnergyOnTheTable {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Exactly
  import opened ThePush
  import opened OneBall
  import opened BothBalls
  import opened NoEnergyFromPairs
  import opened TheTablesContacts
  import Bounces
  import Friction
  import Table
  import Vectors

  // Two balls that together carry no more than one at 63 px a tick never leave a contact near the speed limit of 64.
  lemma FarFromTheLimit(v: Vec, w: Vec, d: Vec, L: real, W: real)
    requires Meets(v, w, d, L, W) && SquareSum(v) + SquareSum(w) <= 4128768 * 4128768
    ensures var M := Closing(v, w, d); Moderate(v, d, M, L) && Moderate(w, Vectors.Back(d), M, L)
  {
    var M := Closing(v, w, d);
    var gx, gy := Given(d.X, M, L), Given(d.Y, M, L);
    TheExact(v, w, d, L, W, gx, gy);
    Known(v); Known(w);
    var a, b, p, q := v.X as real - gx, v.Y as real - gy, w.X as real + gx, w.Y as real + gy;
    NotNegative(a); NotNegative(b); NotNegative(p); NotNegative(q);
    Under63(a); Under63(b); Under63(p); Under63(q);
    TheOtherWay(d.X, M, L); TheOtherWay(d.Y, M, L);
  }
  lemma NotNegative(a: real) ensures Square(a) >= 0.0 { reveal Square; }
  lemma Under63(a: real) requires Square(a) <= 17046725197824.0 ensures Among(a, 4128768.0)
  {
    reveal Square;
    var s := if a >= 0.0 then a else -a;
    assert s * s == a * a;
    RealSquares(s, 4128768.0);
  }
  lemma TheOtherWay(x: int, M: int, L: real) requires L > 0.0 ensures Given(-x, M, L) == -Given(x, M, L)
  {
    reveal Given;
    assert (-x) as real == -(x as real);
    var X := x as real;
    assert (-X) / L == -(X / L);
    NegateFirst(X / L, M as real / L);
  }

  // THE THEOREM. (L and W are the exact distance between the two and the exact speed between them.)
  lemma {:isolate_assertions} EveryContact(balls: Balls, left: int32, factor: int32, L: real, W: real)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 < left <= Unit && 0 <= factor <= 3 * Unit && EndsTouching(balls, left)
    requires var first := Table.First(balls, left); var after := Table.Move(balls, first.Time); var a, b := after[first.Contact.Other], after[first.Contact.Ball];
      IsLength(L, TheTablesContacts.Between(a, b)) && 0.0 <= W && W * W == SpeedSquared(a.Motion.Velocity, b.Motion.Velocity) as real && SquareSum(a.Motion.Velocity) + SquareSum(b.Motion.Velocity) <= 4128768 * 4128768
    ensures var first := Table.First(balls, left); var after := Table.Move(balls, first.Time); var a, b := after[first.Contact.Other], after[first.Contact.Ball];
      var (p, q) := Bounces.Pair(a.Motion, b.Motion, TheTablesContacts.Between(a, b), false, false, factor);
      5 * (SquareSum(p.Velocity) + SquareSum(q.Velocity)) <= 4 * (SquareSum(a.Motion.Velocity) + SquareSum(b.Motion.Velocity)) + 5 * Allowance
  {
    var first := Table.First(balls, left);
    var after := Table.Move(balls, first.Time);
    var a, b := after[first.Contact.Other], after[first.Contact.Ball];
    var d := TheTablesContacts.Between(a, b);
    EveryPair(balls, left, L, W);
    FarFromTheLimit(a.Motion.Velocity, b.Motion.Velocity, d, L, W);
    PairsAddNone(a.Motion, b.Motion, d, factor, L, W);
  }
}
